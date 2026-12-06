# Plates: roadmap

Where the project stands and the path to a presentable prototype. `CLAUDE.md` points here; the design document (`Plates_projektavimo_dokumentas.md`) and the backend spec (`docs/specs/2026-10-26-plates-backend.md`) still define the rules and the full product. This file records what we build now, what we defer and in which order.

## Chosen path: lean prototype (decided 2026-11-29)

Goal: show the section 7 scenario on the real stack (login, PostgreSQL, Angular): the client logs a workout, the coach sees both decisions with reasons, a 1000 kg set is rejected. Plus the section 4 modifiability check on its own branch.

**In scope**

- Backend as in the spec, except the deferred items below: Identity + JWT, gym context from the JWT only, `TenantId` + global query filters, roles and `[Flags] Permission`, invitations, plan limits, admin endpoints (gyms, plan change), exercise catalogue, programs and assignment, Targets and Records, workout `POST` (one transaction, idempotency, concurrency token), coach client list with stuck count and decisions. A gym isolation test for every endpoint.
- Demo data seeded at startup in Development (spec, account decision 8).
- The second scheme ("top set with back-off sets") on its own branch.
- Angular pages: login, the client's workout page (Targets → form → decisions and reasons, rule 1 errors), the coach's client list (stuck count) and a client's decisions.

**Deferred** (stays in the spec, marked there; presented as next steps)

- Angular pages for the owner (invitations, plan usage), the platform administrator (gyms, plans), accepting an invitation, and program creation and assignment. The backend endpoints and their tests are built; the demo uses seeded data and the OpenAPI document instead.
- Custom exercises (spec, account decision 5): catalogue exercises only.
- Moving a client to another coach (spec, account decision 1).
- Editing a program after creation (`PUT /programs/{id}`, part of spec account decision 4). The data model keeps state per client and exercise, so the rule "changed parameters keep the state" holds once editing is added. When program editing adds an exercise, every client whose active program it is needs a fresh exercise state (starting weight, counter 0, no Record) in the same transaction. Otherwise both `GET /me/targets` and `POST /workouts` fail with a 500 for those clients, because both expect a state row for every exercise of the active program (`AssignmentEndpoints`, `WorkoutEndpoints` and the engine). The alternative is for both endpoints to tolerate a missing row; decide in the editing slice.

## Steps

| # | Step | Status | Slices |
|---|---|---|---|
| 1 | Skeleton | done (merged) | `docs/slices/plates-backend/01` |
| 2 | Engine: `Weight`, rules 1–7, validation | done (merged) | `docs/slices/plates-backend/02`–`05` |
| – | Interim demo page for the C# homework | superseded: replaced by the step 4 workout API (`POST /workouts`, slice 14) and its section 7 scenario test (slice 16), merged; the branch `plates-demo` stays (never merged) | `docs/slices/plates-backend/06` |
| 3 | Accounts and login | done (merged) | `docs/slices/plates-backend/07`–`11` |
| 4 | Programs and workouts API | done (merged) | `docs/slices/plates-backend/12`–`16` |
| 5 | Demonstration: demo data, second scheme branch | **in progress**: 17–18 written; 17 next | `docs/slices/plates-backend/17`–`18` |
| 6 | Angular client (lean pages) | planned; needs its own spec first | not written yet |

Write a step's slices (`/to-slices`) when the step starts, not earlier. Update the Status column and link the slice files as they are written.

## Estimate (2026-11-29)

About 10–12 slices left. Hand-written code roughly 2,300–3,400 lines plus 1,100–1,800 lines of tests; the codebase grows to about 3× today's ~1,850 lines. The Angular part is the least certain.

## Packages and tools to add

Check each before adding (`CLAUDE.md` rule) and record why it is needed.

- Step 3–4: `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design` + the `dotnet-ef` tool, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.AspNetCore.Authentication.JwtBearer`, `Testcontainers.PostgreSql` (tests need Docker running).
- Step 6: Angular CLI, NSwag (TypeScript client from the OpenAPI document), an nginx service in `docker-compose.yml`; Angular Material optional.

## Decision log

- 2026-11-29: lean path chosen (above).
- 2026-11-29: `CLAUDE.md`, `docs/` and `.claude/` are tracked in git so every machine and session has them; `csharp-homework.md` stays gitignored.
- 2026-11-30: step 3 sliced into 07–11 (linear). Users carry `TenantId` and are gym-filtered; `IgnoreQueryFilters()` only in login, invitation lookup/accept and admin, each tested (spec, account decision 6). The administrator's owner invitation can include the coach role (decision 3). The coach's client list with the Stuck count moves to step 4.
- 2026-12-05: step 4 sliced into 12–16 (12 → 13 → 14, then 15 and 16 in either order). (A) A negative set weight is checked by the workout endpoint before engine input is built (`Weight` cannot be negative); the error comes from one new public engine method that reuses the engine's set ordinal; when any exist, only the negative-weight errors are listed. (B) Program editing is deferred (above). (C) A program is visible to and assignable by its creator coach only; an owner who is also coach acts as a coach, an owner without the coach role gets 403. Exercise state is per client and exercise: reassignment resets Target and Failure counter, the Record carries over. Workouts are unique by (client, workout ID); a resubmit returns the saved result whatever its body. The Stuck count covers only the active program's exercises.
- 2026-12-05: slice 12 deviation: the program parameter check lives with each scheme in the engine (`ProgressionEngine.TryCreateParameters`), not in the API, so the step 5 scheme needs no endpoint change (design document section 4 wins over the slice's wording).
- 2026-12-05: slice 13: every assignment, including re-assigning the client's active program, resets Target (= the program's starting weight) and the Failure counter for every exercise of the program and keeps the Record; exercises only in the old program keep their state, unlisted. The starting Target is the starting weight as entered, not rounded. Known limitation, deferred to slice 15's notes: two simultaneous assignments for the same client can collide on the unique state index (500).
- 2026-12-05: slice 14: `POST /workouts` (client role, new `LogWorkouts` permission) answers 201 without a Location header, so 200 stays free for slice 15's replay. Checks run in a fixed order and the first failing step answers, saving nothing: request shape (one `detail`; every value nullable so a missing weight is never saved as 0 kg; `sets: null` counts as zero sets), no active program (400 „Jums nepriskirta programa“), negative weights (decision A), then the engine. Only the active program is passed to the engine. The workout stores the calendar date in the client's own offset (`DateOnly`, the date the engine checked) and `SubmittedAt` from the `TimeProvider`; each logged exercise stores its outcome (Target, code, Failure counter, Record) but not the reason, which follows from the code. The client's workout ID is stored without an index; slice 15 adds the unique (client, workout ID).
- 2026-12-05: slice 15: a resubmitted workout ID returns the saved result with 200 (a new workout stays 201). The lookup runs right after the workout ID check, before the rest of the shape check, the active program and the engine, so the body and later program changes do not matter. Guard order option 1: the workout row is inserted first in an explicit transaction, so a same-ID race ends on the unique index (23505, matched by constraint name) and returns the winner's result; the state row's concurrency token is PostgreSQL `xmin`, and a conflict rolls the whole workout back → 409 „Tuo pačiu metu išsaugota kita treniruotė. Pateikite treniruotę dar kartą.“ Slice 13's known limitation is closed: simultaneous assignments answer 409 „Kliento programa ką tik pakeista. Bandykite dar kartą.“ (unique state index or token). The parallel tests use a test-only command gate so the requests really race.
- 2026-12-06: slice 16: `GET /clients` and `GET /clients/{id}/decisions` (coach role, new `ViewClientProgress` permission; an owner without the coach role and a client get 403). Own clients are users with `CoachId` = the caller, as in assignment; another coach's, a missing and another Gym's client get the same 404 „Klientas nerastas“. Stuck is computed in one place (`ClientSummaries.Query`, one SQL query for the whole list): the exercises of the active program whose latest saved outcome is Failure, Deload or Limit. "Latest" orders by `SubmittedAt`, the order the engine progressed the state in, while the decisions list orders by `Date`, then `SubmittedAt` (Position inside a workout); the two differ only for a late-logged workout (an older Date submitted last). Known limitation, no migration: reassignment resets the Failure counter, but an exercise in both the old and the new program keeps its latest saved outcome, so it counts as Stuck until its next workout (fixing it needs an assignment timestamp). The decisions list has no paging (about 150 workouts a year per client); add it when a real client's history needs it. Two additive response fields: `WorkoutResponse.Date` and `WorkoutOutcomeResponse.ExerciseName`; the decisions list reuses `WorkoutResponse`, and `POST /workouts` returns the same names on its 201, replay and race-winner paths. The section 7 scenario test runs through the API only (create, assign, submit); every submit in a multi-workout test gets its own `SubmittedAt` (`TestClock.Freeze(offset)`).
- 2026-12-06: step 5 sliced into 17–18 (17, then 18 cut from `main` after 17 and the slicing docs are merged, so its diff is the section 4 evidence on its own). Slice 17, demo data: seeded at startup only when the environment is Development, `DemoData:Password` is set and no Gym exists (`IgnoreQueryFilters()`, tested); each skip is logged, a password shorter than the minimum fails startup. The state comes from the endpoint handlers (`Create`, `Assign`, `Submit` become `internal`) called with the seeded user's `GymContext`, the path `Section7ScenarioTests` takes over HTTP; the Gym and users are created directly. Demo users `treneris@plates.example` (owner + coach) and `klientas@plates.example` share one password from a user secret or `DEMO_PASSWORD` in `.env`, never committed. The test factory blanks the password, since it runs in Development and loads user secrets. The earlier workout is dated one day before the startup clock. A partial seed stops startup with a message to reset the volume (`docker compose down -v`). Slice 18, the second scheme on `top-set-back-off-scheme`, never merged: Failure first (fewer sets than planned, top set below its min, a back-off set below its min), then Increase (top set at its max; above 500 kg → Limit in the scheme's `Decide`), else Hold; Deload as in double progression; rule 7 over all sets; the 85 % back-off weight is not stored or computed (formula in the slice doc). Known limitation of the section 4 check: the reason texts are the shared `DecisionTexts` sentences, worded for double progression (e.g. Increase speaks of every set); scheme-specific texts would change existing classes. Its status reaches `main` through a docs-only PR after the slice. Slices 12–15 marked done (merged).
