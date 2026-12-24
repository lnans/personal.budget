# Dependencies

Every external dependency of the repository, and why it is needed.

Rules (see `AGENTS.md`):

- Keep external dependencies to a minimum.
- Only use big, well-known libraries (Microsoft, React, etc.).
- Write small utilities and helpers in-house instead of adding a dependency.
- Document every new dependency here, in the section of the workspace that uses it.

Versions are not repeated here: they are pinned in the files listed in each section.

## Root (monorepo)

Pinned in `package.json`.

| Dependency | Kind | Why                                                                                                                                            |
| ---------- | ---- | ---------------------------------------------------------------------------------------------------------------------------------------------- |
| `yarn`     | Tool | Package manager and workspaces (`packageManager` field, binary in `.yarn/releases`).                                                           |
| `turbo`    | Dev  | Runs `build`, `test`, `typecheck`, `format` and `update` across every workspace, in dependency order, caching `build`, `test` and `typecheck`. |

## Backend (`apps/backend`)

### NuGet packages

Pinned in `apps/backend/Directory.Packages.props` (central package management).

| Package                                      | Why                                                                                                  |
| -------------------------------------------- | ---------------------------------------------------------------------------------------------------- |
| `Microsoft.EntityFrameworkCore.SqlServer`    | ORM and SQL Server provider for the persistence layer.                                               |
| `Microsoft.EntityFrameworkCore.Design`       | Design-time services needed by `dotnet ef` to generate migrations. Build-only (`PrivateAssets=all`). |
| `Microsoft.AspNetCore.OpenApi`               | Produces the OpenAPI document describing the endpoints.                                              |
| `Microsoft.Extensions.ApiDescription.Server` | Writes that OpenAPI document to `packages/api/openapi.json` at build time. Build-only.             |

Authentication is written in-house (`src/Api/Authentication`) instead of using `Microsoft.AspNetCore.Authentication.JwtBearer` or ASP.NET Identity. The API is its own and only token issuer, so random tokens looked up in the database are enough: they need no signing key, and signing out or changing the password revokes them at once. Passwords are hashed with the PBKDF2 of `System.Security.Cryptography`.

### NuGet packages (tests)

Used only by `apps/backend/tests/Api.Tests`, pinned in the same `Directory.Packages.props`.

| Package                                     | Why                                                                                                                                                              |
| ------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `xunit.v3.mtp-v2`                           | Test framework, running on Microsoft Testing Platform (`global.json`). Assertions use the built-in `Assert` only.                                                |
| `xunit.runner.visualstudio`                 | Lets IDEs (Visual Studio, Rider, VS Code) discover and run the tests. Build-only.                                                                                |
| `Microsoft.AspNetCore.Mvc.Testing`          | `WebApplicationFactory`: hosts the real API in memory, so tests send real HTTP requests through the whole pipeline.                                              |
| `Microsoft.Testing.Extensions.CodeCoverage` | Code coverage of `Api.dll`, written by `yarn test` to `apps/backend/coverage/coverage.cobertura.xml` (settings and exclusions in `tests/settings.coverage.xml`). |
| `Testcontainers.MsSql`                      | Starts a throwaway SQL Server in Docker, so tests run against the same engine and migrations as production.                                                      |

The database is reset between tests by an in-house helper (`ApiTestFixture.ResetAsync`) instead of Respawn, to avoid a dependency for a few lines of SQL.

### .NET tools

Pinned in `apps/backend/dotnet-tools.json`, restored with `dotnet tool restore`.

| Tool                   | Why                                                                   |
| ---------------------- | --------------------------------------------------------------------- |
| `dotnet-ef`            | Generates and applies EF Core migrations.                             |
| `csharpier`            | Opinionated C# formatter, run by `yarn format` after `dotnet format`. |
| `dotnet-outdated-tool` | Updates NuGet package versions, run by `yarn update`.                 |

### SDK

Pinned in `apps/backend/global.json`: .NET SDK 11, rolling forward to the latest minor version.

## API (`packages/api`)

Pinned in `packages/api/package.json`.

| Dependency              | Kind          | Why                                                                                                                                                                                                            |
| ----------------------- | ------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `zod`                   | Runtime       | Runtime validation of API payloads. The generated `src/generated/schemas.ts` exposes one Zod schema per OpenAPI schema, and derives the TypeScript types from them with `z.infer`.                             |
| `@tanstack/react-query` | Optional peer | Server-state cache of the frontend. `api/react-query` exposes generated `queryOptions` and `mutationOptions`. A peer dependency so the app keeps a single instance, and optional so `api` works without React. |
| `@tanstack/react-query` | Dev           | Same package, installed to type-check the generated options.                                                                                                                                                   |
| `backend`               | Dev           | Workspace link only, so Turbo builds the backend (which writes `openapi.json`) before generating the code.                                                                                                     |
| `@types/node`           | Dev           | Type definitions of the Node APIs (`node:fs`, `node:test`) used by the generator and its tests, for the editor (`tsconfig.json`).                                                                              |
| `typescript`            | Dev           | Runs `yarn typecheck` (`tsc`) on the generator, the client and the generated code. Node only strips types, it never checks them.                                                                               |

The generator (`scripts/generate.ts`) is written in-house instead of using an OpenAPI generator: the backend emits a small, known subset of OpenAPI, and it puts the backend error codes of the custom `x-error-codes` extension on each Zod check, and into a typed `ErrorCode` union.

`request()` uses the native `fetch` instead of axios: headers (bearer tokens), cookies (`credentials`) and `401` handling are hooks of `configureApi`, so no interceptor library is needed.
