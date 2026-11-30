# Plates

SaaS for gyms and personal coaches: a coach assigns strength training programs to clients, and after each logged workout the progression engine calculates the next session's weight and reps.

## Projects

| Project | Purpose |
|---|---|
| `src/Plates.Engine` | Progression rules. Class library with no NuGet packages. |
| `src/Plates.Api` | ASP.NET Core Web API (PostgreSQL). Publishes an OpenAPI document in Development. |
| `tests/Plates.Engine.Tests` | xUnit unit tests for the engine. |
| `tests/Plates.Api.Tests` | xUnit integration tests for the API. |

## Prerequisites

- .NET 10 SDK
- Docker with Compose

## Run

```sh
cp .env.example .env    # then fill in the values in .env
docker compose up --build
```

`.env` entries:

| Name | Required | Purpose |
|---|---|---|
| `POSTGRES_PASSWORD` | yes | PostgreSQL password |
| `JWT_SIGNING_KEY` | yes | JWT signing key, at least 32 characters |
| `PLATFORM_ADMIN_EMAIL`, `PLATFORM_ADMIN_PASSWORD` | no | the platform administrator, created at startup if both are set and it does not exist yet |

This starts PostgreSQL on port 5432 and the API on http://localhost:8080. In Development the API applies database migrations at startup. The OpenAPI document is at http://localhost:8080/openapi/v1.json.

### Outside Docker

Start the database (`docker compose up db`), set the user secrets once, then run the API:

```sh
cd src/Plates.Api
dotnet user-secrets set "ConnectionStrings:Plates" "Host=localhost;Database=plates;Username=plates;Password=<POSTGRES_PASSWORD>"
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 characters>"
dotnet user-secrets set "PlatformAdmin:Email" "<email>"          # optional
dotnet user-secrets set "PlatformAdmin:Password" "<password>"    # optional
dotnet run
```

Outside Development the API does not migrate the database: apply migrations (`dotnet ef database update --project src/Plates.Api`) before starting it.

Migrations: `dotnet tool restore`, then `dotnet ef migrations add <Name> --project src/Plates.Api --output-dir Data/Migrations`.

## Build and test

```sh
dotnet build
dotnet test
```

Tests run on Microsoft.Testing.Platform (set in `global.json`). The API tests start a PostgreSQL container with Testcontainers, so **Docker must be running**.
