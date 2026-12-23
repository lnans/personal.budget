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

| Dependency | Kind | Why                                                                                               |
| ---------- | ---- | ------------------------------------------------------------------------------------------------- |
| `yarn`     | Tool | Package manager and workspaces (`packageManager` field, binary in `.yarn/releases`).              |
| `turbo`    | Dev  | Runs `build`, `format` and `update` across every workspace, in dependency order and with caching. |

## Backend (`apps/backend`)

### NuGet packages

Pinned in `apps/backend/Directory.Packages.props` (central package management).

| Package                                      | Why                                                                                                  |
| -------------------------------------------- | ---------------------------------------------------------------------------------------------------- |
| `Microsoft.EntityFrameworkCore.SqlServer`    | ORM and SQL Server provider for the persistence layer.                                               |
| `Microsoft.EntityFrameworkCore.Design`       | Design-time services needed by `dotnet ef` to generate migrations. Build-only (`PrivateAssets=all`). |
| `Microsoft.AspNetCore.OpenApi`               | Produces the OpenAPI document describing the endpoints.                                              |
| `Microsoft.Extensions.ApiDescription.Server` | Writes that OpenAPI document to `packages/types/openapi.json` at build time. Build-only.             |

### .NET tools

Pinned in `apps/backend/dotnet-tools.json`, restored with `dotnet tool restore`.

| Tool                   | Why                                                                   |
| ---------------------- | --------------------------------------------------------------------- |
| `dotnet-ef`            | Generates and applies EF Core migrations.                             |
| `csharpier`            | Opinionated C# formatter, run by `yarn format` after `dotnet format`. |
| `dotnet-outdated-tool` | Updates NuGet package versions, run by `yarn update`.                 |

### SDK

Pinned in `apps/backend/global.json`: .NET SDK 11, rolling forward to the latest minor version.

## Types (`packages/types`)

Pinned in `packages/types/package.json`.

| Dependency    | Kind    | Why                                                                                                                                                                    |
| ------------- | ------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `zod`         | Runtime | Runtime validation of API payloads. The generated `src/index.ts` exposes one Zod schema per OpenAPI schema, and derives the TypeScript types from them with `z.infer`. |
| `backend`     | Dev     | Workspace link only, so Turbo builds the backend (which writes `openapi.json`) before generating the types.                                                            |
| `@types/node` | Dev     | Type definitions of the Node APIs (`node:fs`, `node:test`) used by the generator and its tests, for the editor (`tsconfig.json`).                                      |

The generator (`scripts/generate.ts`) is written in-house instead of using an OpenAPI generator: the backend emits a small, known subset of OpenAPI, and it puts the backend error codes of the custom `x-error-codes` extension on each Zod check, and into a typed `ErrorCode` union.
