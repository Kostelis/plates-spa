# Plates

SaaS for gyms and personal coaches. A coach assigns strength training programs to clients; after each logged workout, the system calculates the next session's weight and reps for every exercise.

**Source of truth:** `Plates_projektavimo_dokumentas.md` (Lithuanian). Section 3 has the progression engine rules and the test scenarios, section 4 the modifiability requirement, section 5 the structure and stack, section 7 the plan. If this file and the design document disagree on scope or rules, the design document wins. Ask me before changing either.

## Current goal

A presentable prototype by the **lean path**: read `docs/roadmap.md` first. It lists what is in scope, what is deferred, each step's status and the decision log; keep it up to date when a step or slice changes status.

**Now:** Step 8 (UI polish after the author's mobile prototype) spec approved: `docs/specs/2026-12-09-plates-ui-polish.md`; slices 01–04 in `docs/slices/plates-ui-polish/`: 01 (tokens, base, shell), 02 (client workout and decisions pages) and 03 (coach pages) merged (PRs #42–#44), 04 (owner and administrator pages) in progress on branch `ui-polish-owner-admin`, then one author walkthrough of the whole client; prototype screenshots in `docs/design/figma/`. Step 7 is done: spec `docs/specs/2026-12-08-plates-step7.md`, slices 01–11 in `docs/slices/plates-step7/`, merged (PRs #30–#40). The README's "Presenting the full journey" walks the whole scope. Step 6 (Angular client, spec `docs/specs/2026-12-06-plates-client.md`, slices in `docs/slices/plates-client/`) is done, merged (PRs #23–#27). Steps 1–5 are done too; steps 1–2 cover every homework feature; `csharp-homework.md` (repo root, gitignored) lists them with their places. The full backend spec is `docs/specs/2026-10-26-plates-backend.md`; deferred items are marked there. Step 5 seeds the section 7 demo data at startup in Development (slice 17); the second progression scheme (section 4 check, slice 18) lives on branch `top-set-back-off-scheme`, never merged by design.

## Solution layout

```
src/Plates.Engine/          class library, NO dependencies (no EF Core, no ASP.NET). Progression rules only.
src/Plates.Api/             ASP.NET Core Web API, EF Core, PostgreSQL. References Plates.Engine.
tests/Plates.Engine.Tests/  xUnit unit tests for the engine.
tests/Plates.Api.Tests/     xUnit integration tests (WebApplicationFactory + PostgreSQL via Testcontainers).
docker-compose.yml          PostgreSQL and the API.
client/                     Angular app (later session).
```

Target framework: .NET 10.

## Build order

Follows section 7 of the design document, trimmed by the lean path (`docs/roadmap.md`).

1. **Skeleton.** Solution, the four projects, `docker-compose.yml` (PostgreSQL and the API), `.gitignore`, a short `README.md` with run and test commands. The API publishes an OpenAPI document.
2. **Engine.** `Weight`, validation (rule 1) and the progression rules. First write the section 3 scenarios as xUnit tests and show them to me. After I approve them, implement rules 1–7 (including the 500 kg limit and the RIBA decision). Done when all scenarios pass.
3. **Accounts and login.** ASP.NET Core Identity + JWT; the gym comes only from the JWT. Every gym-owned entity has `TenantId` and an EF Core global query filter, from the first entity. Roles (client, coach, owner, platform administrator), invitations by link, plan client limits (5, 30, unlimited). A gym isolation test for every endpoint.
4. **Programs and workouts API.** Program creation and assignment; current Targets and Records; `POST` workout: validate, run the engine, save the workout, per-exercise outcomes, exercise state and records in one transaction, return the next Targets with decision codes. Double submit must not progress twice: a client-generated workout ID (idempotency) and a concurrency token on the exercise state row.
5. **Demonstration.** Demo data with the section 7 scenario; the second progression scheme on a separate branch (section 4).

6. **Angular client.** Skeleton, NSwag-generated API client, the lean pages listed in `docs/roadmap.md`. Needs its own spec first.
7. **Close the gaps to the design document.** The pages the lean path deferred (program creation and assignment, owner and coach invitations with plan usage, accepting an invitation, administrator gyms and plans), owner invitations for clients with a chosen coach, program editing (`PUT /programs/{id}`), and OpenAPI cleanup for NSwag. Spec: `docs/specs/2026-12-08-plates-step7.md`.

## Clarified rules

Decisions that fill gaps in the design document. They are agreed; ask me before changing them.

1. **Record rounding** (rule 7): 1RM is rounded to the nearest 0.1 kg with `MidpointRounding.AwayFromZero` (58.58 → 58.6), not down.
2. **Records above 12 reps** (rule 7): sets with more than 12 reps never produce a record; they still count for the decision rules. If no set qualifies, the record is unchanged.
3. **Extra sets** (rule 1): logging more sets than the program specifies is a validation error and rejects the whole workout, e.g. „Pratime atlikta 4 serijos, programoje numatytos 3“. Fewer sets is valid input and is a failure under rule 5.
4. **Rounding applies to every target** (rule 6), including IŠLAIKYTI: 61 × 8, 8, 6 → 60 kg, IŠLAIKYTI. Cover this with a test.
5. **Clock**: the "date not in the future" check gets the time from an injected `TimeProvider` (BCL, no package).
6. **Validation vs. scheme pipeline**: rule 1 is workout-level, done by `WorkoutValidator` before any scheme runs. `ProgressionSchemeBase` only runs `Decide` → rounding (rule 6) → records (rule 7); rounding and 1RM live in their own classes that the base calls.
7. **Scheme data in JSON from the first migration** (section 4): program exercise has `SchemeKey` + `jsonb` `Parameters`; exercise state has `Target` and `Record` columns + `jsonb` `SchemeState` (holds the failure counter). Each scheme has typed parameter/state classes and (de)serializes them; the API validates the JSON. A new scheme must not need a migration.
8. **Limit before rounding**: `Decide` caps the target at 500 kg (RIBA), then rounding runs. Test: base 498 kg + 5 kg → 500 kg, RIBA.
9. **Skipped exercise** (rules 1, 5): an exercise with no logged sets is skipped, not failed. The client leaves it out of the workout; its Target, Failure counter and Record stay as they are. An exercise entry with zero sets is a validation error: „Pratime neatlikta nė viena serija“. The engine throws `ArgumentException` for a log without sets.

## Rules

- **Tests first** for the engine. After I approve a test, do not change or delete it without asking me.
- **Small steps.** One branch per step, small commits. Stop after each step and summarize what changed and why, so I can review. Do not merge.
- **Always ask before committing.** Show me what will be committed and wait for my approval, every time, including at the end of `/implement`.
- Run `dotnet build` and `dotnet test` before you say a step is done.
- Weights and 1RM use `decimal`, never `double`.
- The gym ID comes only from the auth context, never from the request body or route.
- Keep it lean: thin endpoints, no generic repository layer over EF Core, no abstractions without a current use.
- Code, identifiers and comments in English. User-facing texts (validation errors, decision reasons) in Lithuanian, worded as in section 3.
- Before adding a NuGet package, check that it exists and is maintained, and tell me why it is needed.
- Never commit secrets (passwords, connection strings with passwords, JWT keys). Use user secrets or environment variables.
