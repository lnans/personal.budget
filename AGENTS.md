## Monorepo structure

- Yarn 4 workspaces + Turborepo. Root scripts (`yarn build`, `yarn test`, `yarn typecheck`, `yarn format`, `yarn update`) run the matching script of every workspace through `turbo`.
- Turbo caches `build`, `test` and `typecheck` (not `format` or `update`). A task that generates files inside its workspace declares them as `outputs` in that workspace's `turbo.json`. Files written outside the workspace (like `openapi.json`) are committed instead of cached.
- `apps/backend`: .NET API (`Personal.Budget.slnx`, project in `src/Api`, root namespace `Api`).
- `packages/api`: the API contract and client shared with the frontend. `api` exports the Zod schemas, types and `request()`; `api/react-query` exports the React Query options. See [API contract](#api-contract-openapi-and-types).

## Dependencies

- Keep external dependencies to a minimum, and only from big, well-known libraries (Microsoft, React, etc.). Write small utilities and helpers in-house.
- Document why each new dependency is necessary in `docs/DEPENDENCIES.md`.

## API contract (OpenAPI, types and React Query)

The contract flows in one direction, and each step is generated from the previous one:

1. Entity rules (`ValidXxx`) are the single source of truth for validation.
2. `ValidationRulesSchemaTransformer` writes them into `packages/api/openapi.json` at `dotnet build`: `minLength`, `maxLength`, `pattern`, and `x-error-codes` (`{ minLength, maxLength, pattern, custom: [...] }`, the backend error code of each keyword).
3. `packages/api/scripts/generate.ts` turns `openapi.json` into `packages/api/src/generated/`:
   - `schemas.ts` (`scripts/schemas.ts`): for each schema a `<Name>Schema` Zod constant and a `<Name>` type (`z.infer`). Each check fails with its backend error code as message (`.max(15, { error: "tag.name.too_long" })`). Also the `ErrorCode` union of every validation rule code (`x-error-codes`). Problem codes (`tag.not_found`, `session.unauthorized`) and checks without a rule (`user.current_password.incorrect`) are not in it.
   - `queries.ts` (`scripts/queries.ts`): per resource (the endpoint's tag) a `<resource>Keys` factory, then per endpoint a `<operationId>Query(variables)` (`queryOptions`, for `GET`) or `<operationId>Mutation()` (`mutationOptions`, with `meta: { invalidates: [<resource>Keys.all] }`). Variables are the path and query parameters plus `body`.

Rules:

- Never edit `openapi.json` or `src/generated/` by hand, and never duplicate a backend rule in the frontend: change the entity, then run `yarn build`.
- The generator uses no OpenAPI library on purpose (see `docs/DEPENDENCIES.md`). It throws on any keyword or shape it does not support. When the API needs one, extend `scripts/schemas.ts` or `scripts/queries.ts` and cover it in the matching `.test.ts`. Never work around the error.
- To expose a new kind of constraint (e.g. a number range), change every step in the same change:
  1. Add the `RuleKind` and the rule in `Common/Validation.cs`, passing its kind and value to `Must`.
  2. Handle it in `ValidationRulesSchemaTransformer` (the schema keyword and its `x-error-codes` entry).
  3. Map the keyword and its error code to the Zod check in `scripts/schemas.ts` (add the keyword to `SUPPORTED_KEYWORDS` if missing), and add the key to its `ErrorCodes` type.
  4. Add tests in `scripts/schemas.test.ts`, run `yarn build` and `yarn test`, and check the diffs of `openapi.json` and `src/generated/`.
- A rule without a `RuleKind` (`Custom`) only runs on the backend. Its code is still listed under `x-error-codes.custom` and in `ErrorCode`.
- The package never creates a `QueryClient`: the app owns it, calls `configureApi({ baseUrl, headers, credentials, onUnauthorized })` once (auth goes there), and passes `invalidateFromMeta` to `MutationCache.onSuccess`. Use the generated options with `useQuery`, `useSuspenseQuery`, `useMutation`, `prefetchQuery`, etc. rather than wrapping them in custom hooks. Override `meta` when a mutation invalidates other resources.
- `request()` throws an `ApiError` (`status`, `code`, `codes` by field) on any non-2xx response, and parses every response with its Zod schema.

## Backend Entities

- Location: `Persistence/Entities`, one `internal sealed class` per entity, inheriting `AppBaseEntity<TSelf>`.
- Never redeclare `Id`, `CreatedAt`, `UpdatedAt` or `DeletedAt`. They come from the base class.
- `Id` is assigned by EF when the entity is added to the context (`db.X.Add(...)`). Never read it before that, and never assign it yourself.
- Properties use `private set`. Non-nullable strings are initialized with `= null!`.
- Constructors are private: one parameterless for EF, one taking the values and `createdAt`, which calls `: base(createdAt)`.
- Create only through `static Outcome<T> Create(...)`. Modify only through instance methods returning `Outcome<T>`, such as `Edit(...)`.
- Validate with `Validation.Begin().Check(...).Done()` before changing any state. Return errors, never throw for validation.
- Put rules in `internal static` `ValidXxx` methods (internal so request records can reference them for OpenAPI), and the whole validation chain in one private static `Validate(...)` method shared by `Create`, `Edit` and other methods.
- Normalize inputs (e.g. `Trim()`, `ToUpperInvariant()`) before validating them, and assign the normalized values.
- Put errors in a nested `internal static class Errors`, with codes like `entity.field.reason` in snake_case (e.g. `tag.name.too_long`). Endpoints use them directly (`Tag.Errors.NotFound`): never forward an error through another member of the entity.
- Put length limits in `private const int`, used by validation, error messages and EF config. No magic numbers.
- Never edit files in `Persistence/Migrations` by hand; generate them with `dotnet ef migrations add <Name> --project src/Api -o Persistence/Migrations` (from `apps/backend/`).
- Configure EF in the entity's `Configure` override: set the table name (plural) and properties, then call `base.Configure(builder)` last.
- Never call `DateTimeOffset.UtcNow` in an entity. Receive dates as parameters.
- Entities only depend on `Common` and EF, never on services or helpers such as `Authentication`. Take what those produce as parameters instead: values (`accessTokenHash`) or a function (`Func<string, string> hashPassword`). Checks that need such a helper (e.g. the current password) belong in the endpoint, before calling the entity.
- Soft delete only, through `DeletedAt`. The base query filter already hides deleted rows. The one exception is `Session`: `ExpiredSessionsCleanup` deletes the expired and revoked ones for good.

## Backend Validation rules

In apps/backend/src/Api/Common/Validation.cs

- Add new rules in this class when missing.
- A rule is an extension method on `Rule<T>` in a `<Type>Rules` static class (e.g. `StringRules`), built on `Must`, taking an `Error` and returning `Rule<T>`.
- Name rules after what they check: `NotEmpty`, `MaxLength`, `Matches`, etc.
- Pass the matching `RuleKind` and its value to `Must` (e.g. `RuleKind.MaxLength, max`) so the rule reaches the OpenAPI document and the generated Zod schemas. For a new kind of constraint, follow [API contract](#api-contract-openapi-and-types).

In apps/backend/src/Api/Common/Regexes.cs

- Put any new Regexes in this class when needed.

## Backend API features

When creating a new feature/endpoint:

- One file per feature/endpoint in apps/backend/src/Api/Features
- One endpoint per file: `Features/<Feature>/<Action>.cs` (e.g. `Features/Tags/CreateTag.cs`).
- Every endpoint is a `internal sealed class` inheriting from `ApiEndpoint` (`Configurations/ApiEndpoint.cs`), with the method, path and handler passed to the base constructor. Keep the `()` after the class name. The class name becomes the OpenAPI `operationId` and the `Features/<Feature>` folder its tag, which name the generated React Query options and keys:

  ```csharp
  internal sealed class GetTag() : ApiEndpoint(HttpMethod.Get, "/tags/{id:guid}", Get)
  ```

- Never call `MapGet`, `MapPost`, etc. Endpoints are discovered by reflection in `UseApiEndpoints`; do not register them in `Program.cs`.
- The handler is a `private static async` method. Inject services as handler parameters, never through the class constructor, which must stay parameterless.
- Always accept a `CancellationToken ct` and pass it to every async call.
- Route parameters must have exactly the same name in the path and the handler (`{id:guid}` and `Guid id`). The compiler does not check this.
- Use typed route constraints that match the handler type (`{id:guid}`, `{id:int}`).
- Declare every possible response in the return type with `Results<...>`, and return `TypedResults.*`, never `Results.*`.
- Declare request and response types as top-level `public sealed record`s in the endpoint's file and namespace, above the endpoint class (not nested in it), named `<Action>Request` / `<Action>Response`. A list endpoint returns the list itself (`Ok<IReadOnlyList<ListTagsItem>>`), its elements named `<Action>Item`.
- Link every validated request property to its entity rule with `[property: ValidatedBy<TEntity>(nameof(TEntity.ValidXxx))]`. The OpenAPI document then shows its constraints (`minLength`, `maxLength`, `pattern`) and the error code of each one (`x-error-codes`: `{ minLength, maxLength, pattern, custom: [...] }`). An unresolvable rule fails the build. Constraints describe the value after the entity's normalization (e.g. `Trim()`).
- Never return EF entities; map them to the response record.
- Create entities through their factory method (`Tag.Create(...)`) and return failures with `errors.ToResult()`.
- Create endpoints return `TypedResults.Created($"/<resource>/{id}", response)` (`201`), declared as `Created<XxxResponse>` in `Results<...>`.
- Get the current time from `TimeProvider`, never `DateTime.UtcNow` or `DateTimeOffset.UtcNow`.
- For auth, tags or other metadata, override `Configure(RouteHandlerBuilder builder)`.
- Every endpoint requires a signed-in user (fallback authorization policy). Only public endpoints call `builder.AllowAnonymous()` in `Configure`. See [Authentication](#backend-authentication).
- To extract values from `Outcome<T>`, always use the `IsFailure()` method (never `switch` on the union):

```csharp
if (tagResult.IsFailure(out var tagErrors, out var tag))
{
    return tagErrors.ToResult();
}
```

## Backend authentication

In apps/backend/src/Api/Authentication. Custom bearer tokens, no JWT nor ASP.NET Identity (see `docs/DEPENDENCIES.md`).

- `POST /auth/sign-in` checks the credentials (a `400` with `user.credentials.invalid` under the `""` field when wrong, checked in constant time whether the login exists or not) and starts a `Session`: a random access token and refresh token (`SessionTokens`), with lifetimes from `Auth:AccessTokenLifetime` and `Auth:RefreshTokenLifetime`. `POST /auth/refresh` rotates both tokens (`RefreshTokenHash` is a concurrency token: of two refreshes with the same token, only one succeeds), `POST /auth/sign-out` revokes the session, `PUT /auth/password` revokes every other session of the user.
- `ExpiredSessionsCleanup`, a hosted service, deletes every `Auth:SessionCleanupInterval` the sessions whose refresh token expired or that were revoked. Its first run comes one interval after startup. Tests call `DeleteExpiredSessionsAsync` directly.
- The database only stores SHA-256 hashes of the tokens, and PBKDF2 hashes of the passwords (`PasswordHasher`). Never store or log a token or a password.
- `BearerAuthenticationHandler` reads `Authorization: Bearer <access token>` and answers `401` with the code `session.unauthorized`. `UseApiEndpoints` documents that `401` on every endpoint that does not allow anonymous access.
- Data belongs to a user (`Tag.UserId`): create it with `user.UserId`, and filter every query on it. Another user's row answers as not found (`404`), never `403`, so its existence does not leak. Test that case for every endpoint that reads or changes such a row.
- To get the current user, take a `ClaimsPrincipal user` handler parameter and read `user.UserId` (and `user.SessionId`). Copy them to a local before using them in a query: expression trees cannot hold extension properties.
- When the database has no user at all, deleted ones included, startup creates the default user from `DefaultUser:Login` and `DefaultUser:Password`, and fails if they are missing or invalid. Override them outside development (`DefaultUser__Password`), and remove them once the user exists.

## Backend tests

In apps/backend/tests/Api.Tests (one project, testing the API end to end through HTTP against a real SQL Server started by Testcontainers: Docker must be running).

- One test class per endpoint: `<Feature>/<Action>Tests.cs` (e.g. `Tags/CreateTagTests.cs`), `public sealed`, inheriting `ApiTestBase` (which puts it in the shared collection: one container, tests run one at a time).
- Name tests `<Action>_<Condition>_<Expectation>` (e.g. `Create_WithTooLongName_ReturnsNameTooLong`).
- Send requests with `Client` and the endpoint's request record, and pass `Ct` to every async call.
- `Client` is signed in as `CurrentUser` (`CurrentUserLogin` / `CurrentUserPassword`), `AnonymousClient` is not. Pass `authenticated: false` to `ApiTestBase` for a test that needs no seeded user. Use `SeedUserAsync`, `SignInAsync` and `ClientWithToken` for other users and sessions.
- Every authenticated endpoint has a `<Action>_WithoutToken_ReturnsUnauthorized` test (`ShouldBeUnauthorizedAsync`).
- Use xunit's built-in `Assert` and the helpers of `HttpResponseAssertions` (`ShouldHaveStatusAsync`, `ShouldHaveBodyAsync<T>`, `ShouldBeValidationProblemAsync`). No assertion library.
- Assert error codes as string literals (`"tag.name.required"`), as the frontend sees them: never reference the entity's `Errors`.
- Seed and check the database with `Db` (a context separate from the API's). The database is emptied after every test.
- Time is frozen by `Time` (`TestTimeProvider`): assert dates with exact equality against `Time.UtcNow`, and set it to test date-dependent behaviour.
- `yarn test` runs the project with `dotnet run` (detailed output, test names as sentences from `xunit.runner.json`) and writes the Cobertura report to `apps/backend/coverage/coverage.cobertura.xml`. Exclusions live in `tests/settings.coverage.xml`: only exclude code the API never runs (generated code, design-time and build-time code), never code that merely lacks tests.
- Every new endpoint comes with its tests: the success response, what is saved, and each error code it can return.

## Comments

- Write self-explanatory code: clear names and small methods instead of comments.
- Add a comment only when the code cannot say it: a non-obvious why, a workaround, a hidden constraint. Never paraphrase what the code does.
- No XML doc comments (`///`) by default.

## Errors

- `Error.Validation` → 400 `ValidationProblem` with messages under `errors` and codes under `codes` (both keyed by field).
- `Error.Unauthorized` → 401, `Error.NotFound` → 404, `Error.Conflict` → 409, `Error.Failure` → 500, as `ProblemDetails` with the code under `code`.

## Commands

From the repository root (all workspaces):

- Build: `yarn build`
- Test: `yarn test` (needs Docker for the backend tests)
- Type-check: `yarn typecheck`
- Format: `yarn format`
- Update dependencies: `yarn update`
- Before finishing a change, run `yarn build`, `yarn test`, `yarn typecheck` and `yarn format`.

From `apps/backend/` (backend only):

- Build: `dotnet build` (also regenerates `packages/api/openapi.json`)
- Test: `yarn test` (tests with coverage)
- Format: `yarn format` (runs `dotnet format` and `csharpier`)

## Git workflow

### Branches

- `main` is the only long-lived branch. It must always be releasable.
- Every change goes through a short-lived work branch created from `main` and merged back into `main` through a pull request.
- Name work branches `<type>/<short-kebab-case-description>` (e.g. `feature/tags-crud`):

| Branch      | Use for                                    |
| ----------- | ------------------------------------------ |
| `feature/*` | New functionality.                         |
| `bugfix/*`  | Fixing a bug.                              |
| `hotfix/*`  | Urgent fix of a released version.          |
| `chore/*`   | Tooling, dependencies, refactoring, docs.  |

- Before starting work, check the current branch. If it is `main`, create a work branch first.
- One topic per branch. Keep branches short-lived and rebased on `main`.

### Releases

- Tag versions on `main` only, as `YY.MM.VV` (calendar versioning, no release branches): `VV` is the release number within the month, reset to `01` each month (`26.12.01` is the first release of December 2026).
- For the next version, increment the highest `VV` of `git tag -l 'YY.MM.*'`, or use `01` if there is none.

### Commits

Follow [Conventional Commits](https://www.conventionalcommits.org): `<type>(<scope>): <description>`.

- Types: `feat`, `fix`, `chore`, `refactor`, `docs`, `test`, `perf`, `ci`, `build`.
- Scope: the feature or area touched, in kebab-case (e.g. `tags`, `operations`, `monorepo`, `infra`).
- Description: imperative mood, lowercase, no trailing period, at most 72 characters for the whole first line (e.g. `feat(tags): add color validation`).
- Add a body after a blank line when the change needs explaining (the why, not the what).
- Mark breaking changes with `!` after the scope (`feat(api)!: ...`) and a `BREAKING CHANGE:` footer.
- One logical change per commit. Never commit `wip` messages, secrets or build artifacts (`bin/`, `obj/`). Do commit `packages/api/openapi.json` and `packages/api/src/generated/` when the API changes.

## NEVER DO

- Commits unless explicitly asked
- Push unless explicitly asked
- Add `Co-Authored-By` trailers or any AI attribution (e.g. "Generated with Claude Code") to commit messages or pull request descriptions
- Commit or push directly to `main`
- Force-push to `main`, or move or delete a version tag
