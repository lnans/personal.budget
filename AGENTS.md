## Dependencies

The main rule to follow on this repository is:

- Less external dependencies whenever possible.
- External dependencies allowed from big and well-known libraries (e.g., Microsoft, React, ect...).
- Avoid adding new dependencies for small utilities or helpers; prefer writing them in-house.
- Foreach new dependency, ask yourself if it is really necessary and if it could be implemented in-house instead.
- Foreach new dependency, document why it is necessary under `docs/DEPENDENCIES.md`.

## Backend Entities

- Location: `Persistence/Entities`, one `internal sealed class` per entity, inheriting `AppBaseEntity<TSelf>`.
- Never redeclare `Id`, `CreatedAt`, `UpdatedAt` or `DeletedAt`. They come from the base class.
- `Id` is assigned by EF when the entity is added to the context (`db.X.Add(...)`). Never read it before that, and never assign it yourself.
- Properties use `private set`. Non-nullable strings are initialized with `= null!`.
- Constructors are private: one parameterless for EF, one taking the values and `createdAt`, which calls `: base(createdAt)`.
- Create only through `static Outcome<T> Create(...)`. Modify only through instance methods returning `Outcome<T>`, such as `Edit(...)`.
- Validate with `Validation.Begin().Check(...).Done()` before changing any state. Return errors, never throw for validation.
- Put rules in private static `ValidXxx` methods, and the whole validation chain in one private static `Validate(...)` method shared by `Create`, `Edit` and other methods.
- Normalize inputs (e.g. `Trim()`, `ToUpperInvariant()`) before validating them, and assign the normalized values.
- Put errors in a nested `private static class Errors`, with codes like `entity.field.reason` in snake_case (e.g. `tag.name.too_long`).
- Put length limits in `private const int`, used by validation, error messages and EF config. No magic numbers.
- Never edit files in `Persistence/Migrations` by hand; generate them with `dotnet ef migrations add <Name> --project src/Personal.Budget.Api -o Persistence/Migrations` (from `backend/`).
- Configure EF in the entity's `Configure` override: set the table name (plural) and properties, then call `base.Configure(builder)` last.
- Never call `DateTimeOffset.UtcNow` in an entity. Receive dates as parameters.
- Soft delete only, through `DeletedAt`. The base query filter already hides deleted rows.

## Backend Validation rules

In backend/src/Personal.Budget.Api/Common/Validation.cs

- Add new rules in this class when missing.
- A rule is an extension method on `Rule<T>` in a `<Type>Rules` static class (e.g. `StringRules`), built on `Must`, taking an `Error` and returning `Rule<T>`.
- Name rules after what they check: `NotEmpty`, `MaxLength`, `Matches`, etc.

In backend/src/Personal.Budget.Api/Common/Regexes.cs

- Put any new Regexes in this class when needed.

## Backend API features

When creating a new feature/endpoint:

- One file per feature/endpoint in backend/src/Personal.Budget.Api/Features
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

## Errors

- `Error.Validation` → 400 `ValidationProblem` with messages under `errors` and codes under `codes` (both keyed by field).
- `Error.NotFound` → 404, `Error.Conflict` → 409, `Error.Failure` → 500, as `ProblemDetails` with the code under `code`.

## Commands (from `backend/`)

- Build: `dotnet build` (also regenerates `frontend/src/types.generated.ts` in Debug)
- Format: `./format.sh`
- Before finishing a change, run `dotnet build` and `./format.sh`.

## NEVER DO

- Commits unless explicitly asked
- Push unless explicitly asked
