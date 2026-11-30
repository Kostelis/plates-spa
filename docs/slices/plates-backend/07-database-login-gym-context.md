# 07: Database, login and gym context

**What to build:** the API gets a PostgreSQL database, accounts and login. A user logs in with email and password and receives a JWT; `GET /me` tells them who they are, their roles and their Gym, all taken from the token. The platform administrator exists from the first start (created from configuration) and has no Gym. Gym-owned data is separated by `TenantId` and an EF Core global query filter from the first entity, users included. Integration tests run against a real PostgreSQL in Docker, with helpers that later slices and step 4 reuse.

This is the step 3 tracer: every later account slice and every step 4 endpoint plugs into the gym context, the filter and the test fixture built here.

**Blocked by:** None (can start immediately).

**Status:** done

**Branch:** before any change, create `accounts-login-tracer` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation (`tests/Plates.Api.Tests`, `WebApplicationFactory` + PostgreSQL via Testcontainers):
  - correct email and password → 200 with a JWT; wrong password and unknown email → 401 with the same body, so the response does not reveal which accounts exist;
  - `GET /me` without a token → 401;
  - `GET /me` for an owner, a coach and a client of a Gym returns their user ID, name, roles and that Gym's ID and name;
  - `GET /me` for the platform administrator returns the administrator role and no Gym (no error, no empty-Guid Gym);
  - gym isolation: two seeded Gyms; `GET /me` for a user of gym A never shows gym B; with gym A's context the database returns only gym A's users, and with the administrator's context (no Gym) it returns no gym users;
  - the administrator is created at startup from configuration, and a second start does not create a duplicate;
  - the existing OpenAPI test still passes (it now runs against the shared database fixture).
- [x] Packages, each checked to exist and be maintained, with the reason given to the author before adding (`CLAUDE.md` rule):
  - `Npgsql.EntityFrameworkCore.PostgreSQL`: EF Core provider for PostgreSQL (`jsonb` for scheme data in step 4);
  - `Microsoft.EntityFrameworkCore.Design` and the `dotnet-ef` local tool (tool manifest): migrations;
  - `Microsoft.AspNetCore.Identity.EntityFrameworkCore`: users, password hashing, roles;
  - `Microsoft.AspNetCore.Authentication.JwtBearer`: JWT validation;
  - `Testcontainers.PostgreSql` (test project): a real PostgreSQL for integration tests; tests need Docker running (README says so).
- [x] Entities and the first migration:
  - `Gym`: ID, name, Plan. The Plan has three values with client limits 5, 30 and unlimited; a new Gym starts on the 5-client plan. `Gym` is the tenant itself, not gym-owned, so it has no filter.
  - Identity user: nullable `TenantId` (null only for the platform administrator), display name, nullable `CoachId` (filled for clients in slice 09). Users are gym-owned and gym-filtered.
  - Identity roles: client, coach, owner, platform administrator.
  - Email is the user name, unique across all Gyms (a user belongs to exactly one Gym).
- [x] Gym context: a scoped service that reads user ID, roles and `TenantId` only from the JWT claims, never from the route or body. For the platform administrator and anonymous requests the Gym is null.
- [x] Global query filter: every gym-owned entity is filtered by the gym context's `TenantId`, set up so the next gym-owned entity gets it without new code at each query. A null Gym matches no gym-owned row.
- [x] `IgnoreQueryFilters()` only in the named bypass places (spec, account decision 6). This slice adds the first one: login looks a user up by email across Gyms. Its test is the login test above.
- [x] `POST /auth/login` (anonymous): email and password → JWT with user ID, display name, roles and `TenantId` (when the user has a Gym). Lifetime 8 hours; no refresh tokens. The 401 body has one Lithuanian message:
  - „Neteisingas el. paštas arba slaptažodis“
- [x] `GET /me` (authenticated): user ID, display name, roles, Gym (ID and name) or null. Read from the gym context, with the Gym's name loaded from the database.
- [x] Platform administrator bootstrap at startup: email and password from configuration (user secrets locally, environment variables in Docker); skipped with a log line if not configured; never duplicated.
- [x] Migrations applied at startup in Development and in tests; demo data is not part of this slice (step 5).
- [x] Secrets: the JWT signing key and the administrator password come from user secrets or environment variables, never committed. `docker-compose.yml` passes them from `.env`; `.env.example` lists the names without values. The connection string with the password stays out of the repository.
- [x] Test fixture for later slices: one PostgreSQL container shared by the API test collection; helpers that seed a Gym with an owner, coach and client directly through the database and return an authenticated `HttpClient` for any of them, so tests do not depend on the invitation flow.
- [x] Thin endpoints, no repository layer over EF Core. OpenAPI document includes both endpoints and the bearer scheme.
- [x] README: user secrets to set, the `.env` entries, "tests need Docker".
- [x] `dotnet build` and `dotnet test` pass; engine tests unchanged.

## Deviations

- **Second gym filter bypass: the administrator bootstrap.** The administrator has no Gym and a null Gym matches no user row, so the "already exists?" check uses `IgnoreQueryFilters()` too (`PlatformAdminBootstrap`); covered by the bootstrap test. Agreed with the author, 2026-11-30.
- **Errors are ProblemDetails**, not a custom body, so the whole API has one error shape: the Lithuanian text is in `detail`. `UseStatusCodePages` gives empty 401/403 responses the same shape. The login test compares status, title and detail and ignores `traceId`. Author's change, 2026-11-30.
- **Extra tests** (author's request): `/me` with a token signed by a wrong key and with an expired token returns 401; the OpenAPI document lists `/auth/login`, `/me` and the bearer scheme.
- **Plan values** are `UpTo5Clients` (default), `UpTo30Clients` and `Unlimited`; the limit numbers themselves are added in slice 11, where they are first used.
- **Login timing:** for an unknown email the password is checked against a fixed dummy hash, so a 401 takes as long as for a wrong password and timing does not reveal which accounts exist. An empty email or password gets the same 401. Added after review, 2026-11-30.
- **Migrations outside Development** are not applied at startup (the slice names only Development and tests), while the administrator bootstrap runs in every environment: an unmigrated Production database fails at startup. Accepted for the prototype; the README says to apply migrations first. Author's decision, 2026-11-30.
- **Versions:** EF Core Design and `dotnet-ef` are 10.0.15 to match the EF Core runtime that Npgsql 10.0.4 brings in; the ASP.NET Core packages stay on 10.0.14.
