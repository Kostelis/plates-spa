# Plates

SaaS for gyms and personal coaches: a coach assigns strength training programs to clients, and after each logged workout the progression engine calculates the next session's weight and reps.

## Projects

| Project | Purpose |
|---|---|
| `src/Plates.Engine` | Progression rules. Class library with no NuGet packages. |
| `src/Plates.Api` | ASP.NET Core Web API (PostgreSQL). Publishes an OpenAPI document in Development. |
| `tests/Plates.Engine.Tests` | xUnit unit tests for the engine. |
| `tests/Plates.Api.Tests` | xUnit integration tests for the API. |
| `client/` | Angular client (plain HTML and CSS), served by nginx in Compose. |

## Prerequisites

- .NET 10 SDK
- Docker with Compose
- Node 24, only for client development (Compose builds the client itself)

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
| `DEMO_PASSWORD` | no | Development only: the password of both demo users; when set, the demo data is seeded at startup into a database with no Gym (see [Presenting the demo](#presenting-the-demo)). At least 8 characters. |

This starts PostgreSQL on port 5432, the API on http://localhost:8080 and the client on http://localhost:4200. The client's nginx forwards `/api/` to the API with the prefix stripped, so the browser talks to one origin. In Development the API applies database migrations at startup. The OpenAPI document is at http://localhost:8080/openapi/v1.json.

nginx looks up the API's address once, when it starts: if only the `api` container is recreated, run `docker compose restart client`.

### Outside Docker

Start the database (`docker compose up db`), set the user secrets once, then run the API:

```sh
cd src/Plates.Api
dotnet user-secrets set "ConnectionStrings:Plates" "Host=localhost;Database=plates;Username=plates;Password=<POSTGRES_PASSWORD>"
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 characters>"
dotnet user-secrets set "PlatformAdmin:Email" "<email>"          # optional
dotnet user-secrets set "PlatformAdmin:Password" "<password>"    # optional
dotnet user-secrets set "DemoData:Password" "<password>"         # optional, Development only: seeds the demo data
dotnet run
```

### Presenting the demo

With `DEMO_PASSWORD` in `.env` (or the `DemoData:Password` user secret), the first Development start on an empty database seeds the design document's section 7 scenario: one Gym, a coach who is also the owner, and a client with the section 7 program and one earlier workout, computed by the engine. Both users log in with the configured password:

| User | Email |
|---|---|
| coach (owner + coach) | `treneris@plates.example` |
| client | `klientas@plates.example` |

The flow in the browser, on http://localhost:4200 (`docker compose up --build`). Each tab keeps its own session, so the client and the coach can be shown side by side:

1. Sign in as `klientas@plates.example`. The workout page shows the Targets: squat 60 kg, bench press 47,5 kg.
2. Log squat 60 × 8, 8, 8 and bench press 47,5 × 7, 5, 4 (the weights are prefilled with the Targets; type the reps), then „Išsaugoti treniruotę“. The result: squat 65 kg DIDINTI, Record 76,0 („Naujas rekordas!“); bench press 42,5 kg MAŽINTI.
3. In a second tab, sign in as `treneris@plates.example`. The client list shows Mantas Klientas with „Įstrigę pratimai“ 1; open the client to see both workouts' decisions with their reasons.
4. Back in the client's tab, „Nauja treniruotė“ (Targets 65 kg and 42,5 kg). Type 1000 as the weight of squat set 2, fill in the other reps and save: the workout is rejected with „2-osios serijos svoris 1000 kg viršija 500 kg ribą“ under set 2, and nothing changes (reload: the Targets are still 65 kg and 42,5 kg; the coach's tab still shows two workouts).

The deferred pages (owner, platform administrator, invitations, programs) have no client yet; their endpoints are used through the API.

#### Through the API

The same flow through the OpenAPI document or any HTTP client:

1. Log in as the client (`POST /auth/login`), then `GET /me/targets`: squat 60 kg, bench press 47,5 kg.
2. `POST /workouts` with today's date: squat 60 × 8, 8, 8 and bench press 47,5 × 7, 5, 4 → squat 65 kg (Increase), Record 76,0; bench press 42,5 kg (Deload).
3. Log in as the coach: `GET /clients` (Stuck count 1), then `GET /clients/{id}/decisions` shows both workouts' decisions with reasons.
4. As the client, `POST /workouts` with a 1000 kg set: rejected with 400, nothing changes.

To start again from the seeded state, reset the database volume: `docker compose down -v`, then `docker compose up`. A start on a database that already has a Gym seeds nothing; if seeding fails halfway, startup stops and asks for the same reset.

Outside Development the API does not migrate the database: apply migrations (`dotnet ef database update --project src/Plates.Api`) before starting it.

Migrations: `dotnet tool restore`, then `dotnet ef migrations add <Name> --project src/Plates.Api --output-dir Data/Migrations`.

## Build and test

```sh
dotnet build
dotnet test
```

Tests run on Microsoft.Testing.Platform (set in `global.json`). The API tests start a PostgreSQL container with Testcontainers, so **Docker must be running**.

The client's tests (Vitest, no running API needed) and production build:

```sh
cd client
npm test
npm run build
```

## Client development

`ng serve` and the Compose client both use port 4200, so start only the database and the API from Compose (if the whole stack is running, `docker compose stop client` frees the port):

```sh
docker compose up --build db api
cd client
npm ci
npm start        # ng serve on http://localhost:4200; /api is proxied to the API on 8080, as nginx does
```

`npm test` runs the unit tests, `npm run build` the production build (`client/dist/`).

### Regenerating the API client

The TypeScript client (`client/src/app/api/plates-api.ts`) is generated by NSwag from a committed snapshot of the OpenAPI document (`client/openapi.json`), so the client builds without a running API. After an API change, start the Development API on 8080 (`docker compose up --build db api`), then:

```sh
cd client
npm run generate:api   # downloads the document into openapi.json, then runs NSwag
```

Commit `openapi.json` and `plates-api.ts` together.
