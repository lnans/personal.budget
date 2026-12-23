## Monorepo structure

- Yarn 4 workspaces + Turborepo. Root scripts (`yarn build`, `yarn test`, `yarn format`, `yarn update`) run the matching script of every workspace through `turbo`.
- Turbo caches `build` and `test` (not `format` or `update`). A task that generates files inside its workspace declares them as `outputs` in that workspace's `turbo.json`. Files written outside the workspace (like `openapi.json`) are committed instead of cached.
- `apps/backend`: .NET API (`Personal.Budget.slnx`, project in `src/Api`, root namespace `Api`).
- `packages/types`: generated `openapi.json` and `src/index.ts`, the API contract shared with the frontend. See [API contract](#api-contract-openapi-and-types).

## Dependencies

The main rule to follow on this repository is:

- Less external dependencies whenever possible.
- External dependencies allowed from big and well-known libraries (e.g., Microsoft, React, ect...).
- Avoid adding new dependencies for small utilities or helpers; prefer writing them in-house.
- Foreach new dependency, ask yourself if it is really necessary and if it could be implemented in-house instead.
- Foreach new dependency, document why it is necessary under `docs/DEPENDENCIES.md`.

## API contract (OpenAPI and types)

The contract flows in one direction, and each step is generated from the previous one:

1. Entity rules (`ValidXxx`) are the single source of truth for validation.
2. `ValidationRulesSchemaTransformer` writes them into `packages/types/openapi.json` at `dotnet build`: `minLength`, `maxLength`, `pattern`, and `x-error-codes` (`{ minLength, maxLength, pattern, custom: [...] }`, the backend error code of each keyword).
3. `packages/types/scripts/generate.ts` turns `openapi.json` into `packages/types/src/index.ts`. For each schema it writes a `<Name>Schema` Zod constant and a `<Name>` type (`z.infer`). Each check fails with its backend error code as message (`.max(15, { error: "tag.name.too_long" })`). It also writes the `ErrorCode` union of every code.

Rules:

- Never edit `openapi.json` or `src/index.ts` by hand, and never duplicate a backend rule in the frontend: change the entity, then run `yarn build`.
- The generator uses no OpenAPI library on purpose (see `docs/DEPENDENCIES.md`). It throws on any keyword or shape it does not support. When the API needs one, extend `generate.ts` and cover it in `generate.test.ts`. Never work around the error.
- To expose a new kind of constraint (e.g. a number range), change every step in the same change:
  1. Add the `RuleKind` and the rule in `Common/Validation.cs`, passing its kind and value to `Must`.
  2. Handle it in `ValidationRulesSchemaTransformer` (the schema keyword and its `x-error-codes` entry).
  3. Map the keyword and its error code to the Zod check in `generate.ts` (add the keyword to `SUPPORTED_KEYWORDS` if missing), and add the key to its `ErrorCodes` type.
  4. Add tests in `generate.test.ts`, run `yarn build` and `yarn test`, and check the diffs of `openapi.json` and `src/index.ts`.
- A rule without a `RuleKind` (`Custom`) only runs on the backend. Its code is still listed under `x-error-codes.custom` and in `ErrorCode`.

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
- Put errors in a nested `private static class Errors`, with codes like `entity.field.reason` in snake_case (e.g. `tag.name.too_long`).
- Put length limits in `private const int`, used by validation, error messages and EF config. No magic numbers.
- Never edit files in `Persistence/Migrations` by hand; generate them with `dotnet ef migrations add <Name> --project src/Api -o Persistence/Migrations` (from `apps/backend/`).
- Configure EF in the entity's `Configure` override: set the table name (plural) and properties, then call `base.Configure(builder)` last.
- Never call `DateTimeOffset.UtcNow` in an entity. Receive dates as parameters.
- Soft delete only, through `DeletedAt`. The base query filter already hides deleted rows.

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
- Every endpoint is a `internal sealed class` inheriting from `ApiEndpoint` (`Configurations/ApiEndpoint.cs`), with the method, path and handler passed to the base constructor. Keep the `()` after the class name:

  ```csharp
  internal sealed class GetTag() : ApiEndpoint(HttpMethod.Get, "/tags/{id:guid}", Get)
  ```

- Never call `MapGet`, `MapPost`, etc. Endpoints are discovered by reflection in `UseApiEndpoints`; do not register them in `Program.cs`.
- The handler is a `private static async` method. Inject services as handler parameters, never through the class constructor, which must stay parameterless.
- Always accept a `CancellationToken ct` and pass it to every async call.
- Route parameters must have exactly the same name in the path and the handler (`{id:guid}` and `Guid id`). The compiler does not check this.
- Use typed route constraints that match the handler type (`{id:guid}`, `{id:int}`).
- Declare every possible response in the return type with `Results<...>`, and return `TypedResults.*`, never `Results.*`.
- Declare request and response types as top-level `public sealed record`s in the endpoint's file and namespace, above the endpoint class (not nested in it), named `<Action>Request` / `<Action>Response`.
- Link every validated request property to its entity rule with `[property: ValidatedBy<TEntity>(nameof(TEntity.ValidXxx))]`. The OpenAPI document then shows its constraints (`minLength`, `maxLength`, `pattern`) and the error code of each one (`x-error-codes`: `{ minLength, maxLength, pattern, custom: [...] }`). An unresolvable rule fails the build. Constraints describe the value after the entity's normalization (e.g. `Trim()`).
- Never return EF entities; map them to the response record.
- Create entities through their factory method (`Tag.Create(...)`) and return failures with `errors.ToResult()`.
- Create endpoints return `TypedResults.Created($"/<resource>/{id}", response)` (`201`), declared as `Created<XxxResponse>` in `Results<...>`.
- Get the current time from `TimeProvider`, never `DateTime.UtcNow` or `DateTimeOffset.UtcNow`.
- For auth, tags or other metadata, override `Configure(RouteHandlerBuilder builder)`.
- To extract values from `Outcome<T>`, always use the `IsFailure()` method (never `switch` on the union):

```csharp
if (tagResult.IsFailure(out var tagErrors, out var tag))
{
    return tagErrors.ToResult();
}
```

## Comments

- Write self-explanatory code: clear names and small methods instead of comments.
- Add a comment only when the code cannot say it: a non-obvious why, a workaround, a hidden constraint. Never paraphrase what the code does.
- No XML doc comments (`///`) by default.

## Errors

- `Error.Validation` → 400 `ValidationProblem` with messages under `errors` and codes under `codes` (both keyed by field).
- `Error.NotFound` → 404, `Error.Conflict` → 409, `Error.Failure` → 500, as `ProblemDetails` with the code under `code`.

## Commands

From the repository root (all workspaces):

- Build: `yarn build`
- Test: `yarn test`
- Format: `yarn format`
- Update dependencies: `yarn update`

From `apps/backend/` (backend only):

- Build: `dotnet build` (also regenerates `packages/types/openapi.json`)
- Format: `yarn format` (runs `dotnet format` and `csharpier`)
- Before finishing a change, run `yarn build`, `yarn test` and `yarn format` from the root.

## Git workflow

### Branches

- `main` is the only long-lived branch. It must always be releasable. Never commit to it directly.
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

- Versions are tagged on `main` as `YY.MM.VV` (calendar versioning, not Semantic Versioning). There are no release branches.
  - `YY`: two-digit year of the release (e.g. `26` for 2026).
  - `MM`: two-digit month of the release (`01` to `12`).
  - `VV`: two-digit release number within that month, starting at `01` and reset every month.
  - Examples: `26.12.01` is the first release of December 2026, `26.12.02` the second, `27.01.01` the first of January 2027.
- To pick the next version, list the existing tags of the current month (`git tag -l 'YY.MM.*'`) and increment the highest `VV`, or use `01` if there is none.
- Only tag a commit that is already on `main`.

### Commits

Follow [Conventional Commits](https://www.conventionalcommits.org): `<type>(<scope>): <description>`.

- Types: `feat`, `fix`, `chore`, `refactor`, `docs`, `test`, `perf`, `ci`, `build`.
- Scope: the feature or area touched, in kebab-case (e.g. `tags`, `operations`, `monorepo`, `infra`).
- Description: imperative mood, lowercase, no trailing period, at most 72 characters for the whole first line (e.g. `feat(tags): add color validation`).
- Add a body after a blank line when the change needs explaining (the why, not the what).
- Mark breaking changes with `!` after the scope (`feat(api)!: ...`) and a `BREAKING CHANGE:` footer.
- One logical change per commit. Never commit `wip` messages, secrets or build artifacts (`bin/`, `obj/`). Do commit `packages/types/openapi.json` and `packages/types/src/index.ts` when the API changes.

## NEVER DO

- Commits unless explicitly asked
- Push unless explicitly asked
- Add `Co-Authored-By` trailers or any AI attribution (e.g. "Generated with Claude Code") to commit messages or pull request descriptions
- Commit or push directly to `main`
- Force-push to `main`, or move or delete a version tag
