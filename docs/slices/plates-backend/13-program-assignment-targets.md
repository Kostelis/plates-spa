# 13: Program assignment, current Targets and Records

**What to build:** a coach assigns one of their programs to one of their own clients. The client then sees today's Target and their Record for every exercise of the program, so the workout form can be pre-filled. A client has one active program; assigning a new one replaces the old.

**Blocked by:** 12 (Exercise catalogue and program creation).

**Status:** done (branch `program-assignment-targets`, not merged)

**Branch:** before any change, create `program-assignment-targets` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation:
  - the coach assigns a program to their client; the client's `GET /me/targets` lists every exercise of the program with name, sets, rep range, Target = starting weight and no Record;
  - a client with no active program gets an empty list (not an error);
  - reassignment, three separate tests on an exercise both programs contain, after its state has changed (Target, Failure counter and Record set directly in the database):
    - the Target becomes the new program's starting weight;
    - the Failure counter becomes 0;
    - the Record carries over unchanged;
  - after reassignment, exercises only in the old program are no longer listed; exercises only in the new program start fresh (starting weight, counter 0, no Record);
  - a coach cannot assign another coach's program, nor assign to another coach's client in the same Gym; an owner without the coach role → 403; a client cannot assign;
  - `GET /me/targets` as a coach or owner without the client role → 403;
  - gym isolation: a coach of gym A cannot assign gym B's program or assign to gym B's client (same response as a missing ID, so it reveals nothing); gym B's states never appear in gym A's Targets.
- [x] Exercise state is per client and exercise, not per program: Target and Record columns, `jsonb` SchemeState (Failure counter), gym-owned (clarified rule 7). It survives a program change, which is how the Record carries over (spec, account decision 4).
- [x] Assignment: one active program per client. Assigning sets the active program and, for every exercise of the new program, sets Target = starting weight and resets the scheme state (counter 0); the Record stays if a state already exists, else none. One transaction.
- [x] A missing or foreign program or client → 404 with a Lithuanian `detail`; texts shown with the tests.
- [x] Permission flags: assignment for the coach role; viewing own Targets for the client role.
- [x] Weights in responses are numbers of kg (`decimal`), not formatted strings.
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Implementation notes (2026-12-05)

### Approved decisions

- **`PUT /clients/{clientId:guid}/program`**, body `{ "programId": "…" }` → **204**, no body. Coach only, flag `AssignPrograms`. Checks in this order; a failed request changes nothing:
  1. `programId` missing or null → 400 „Pasirinkite programą“;
  2. the client is not the caller's own (missing, another Gym, another coach's client, not a client at all) → 404 „Klientas nerastas“. "Own" means `User.CoachId == caller's user ID`; the gym filter on `Users` hides other Gyms;
  3. the program is not the caller's own (missing, another Gym, another coach's; author's decision C) → 404 „Programa nerasta“.
  A foreign ID gets exactly the response of a missing one (same status, title, detail). A foreign client with a foreign program → „Klientas nerastas“ (the order is tested). 404s use `TypedResults.Problem(detail: …, statusCode: 404)`, as in `AdminEndpoints`/`InvitationEndpoints`; the 400 the same way with `detail` (not `RequestErrors.Problem`, which is for exercise lists).
- **`GET /me/targets`**: client only, flag `ViewOwnTargets`. Returns `[{ exerciseId, exerciseName, schemeKey, sets, parameters, target, record }]` for the active program's exercises in program order (`Position`); `[]` (200) with no active program. `sets` comes from `engine.PlannedSets(new ProgramExercise(...))` (scheme-agnostic); `parameters` is the normalized JSON stored by slice 12 (defaults filled in), parsed to a `JsonElement` as `ProgramResponse.ParseParameters` does; `target` and `record` are `decimal` kg numbers, `record` null when none. No flat `minReps`/`maxReps`: they belong to double progression only.
- **Active program:** `User.ActiveProgramId` (`Guid?`, FK to `Programs`, `Restrict`).
- **Exercise state:** `ClientExerciseState` (table `ExerciseStates`; not `ExerciseState`, the engine's type): `Id`, `TenantId` (`IGymOwned`), `ClientId` (FK Users), `ExerciseId` (FK Exercises), `Target numeric(5,1)` not null, `Record numeric(5,1)` null, `SchemeState jsonb` not null, unique `(ClientId, ExerciseId)`. Per client and exercise, not per program. Slice 15 adds the concurrency token (e.g. `xmin`); nothing here blocks it.
- **Engine `Start`:** `IProgressionScheme.Start(JsonElement parameters) → ExerciseStart(Weight Target, JsonElement SchemeState)`. `ProgressionSchemeBase.Start` = `new(StartingTarget(Read<TParameters>(parameters)), JsonSerializer.SerializeToElement(new TState(), JsonSerializerOptions.Web))` with a new `protected abstract Weight StartingTarget(TParameters parameters)`; `DoubleProgressionScheme.StartingTarget` returns `parameters.StartingWeight`. `ProgressionEngine.Start(ProgramExercise exercise) => Scheme(exercise.SchemeKey).Start(exercise.Parameters)` (unknown key → `ArgumentException` naming it, through the existing `Scheme`). **Target = starting weight exactly as entered, no rounding** (author, 2026-12-05). The stored state is then `{"failureCount":0}`, written by the scheme, so a new scheme needs no migration and no endpoint change.
- **Every assignment resets** Target (= starting weight) and the scheme state (counter 0) for every exercise of the program and **keeps the Record**: an existing row is updated, a missing one inserted with no Record. This includes re-assigning the client's active program (the coach's explicit choice, author 2026-12-05): "the same request twice gives the same result" holds only if no workout is logged in between. One transaction (`SaveChangesAsync` once after setting `ActiveProgramId` and the states is enough; or an explicit transaction).
- **Old-only state rows stay untouched**; they are just not listed.
- **Flags:** `AssignPrograms = 64` (coach), `ViewOwnTargets = 128` (client). `PermissionTests`: only the expected-flag values of the coach row, the client row and `AUserWithSeveralRolesGetsTheFlagsOfEach` changed (approved).
- **Texts:** „Pasirinkite programą“ (400), „Klientas nerastas“ (404), „Programa nerasta“ (404).

### Deviations

- **Known limitation (deferred, author 2026-12-05):** two simultaneous assignments for the same client can both insert the same new state row; the unique `(ClientId, ExerciseId)` index turns the second into a 500. Slice 15's concurrency token on the state row does not prevent this (it guards updates, not inserts). Not fixed now; a line goes into slice 15's doc so it is considered there. **Closed in slice 15** (author, 2026-12-05): both races answer 409 „Kliento programa ką tik pakeista. Bandykite dar kartą.“

### What was built

- **Engine.** `IProgressionScheme.Start` → `ExerciseStart(Target, SchemeState)`. `ProgressionSchemeBase.Start` reads the parameters, asks the new `protected abstract Weight StartingTarget(TParameters)` and serializes a fresh `TState` with the `Web` options (`{"failureCount":0}` for double progression). `DoubleProgressionScheme.StartingTarget` returns `StartingWeight`, not rounded. `ProgressionEngine.Start(ProgramExercise)` dispatches through `Scheme`, so an unknown key throws `ArgumentException` naming it.
- **Permissions.** `RolePermissions`: coach gets `AssignPrograms`, client gets `ViewOwnTargets`.
- **Endpoints.** `src/Plates.Api/Programs/AssignmentEndpoints.cs`, registered in `Program.cs` after the program endpoints, tag `Programs`:
  - `PUT /clients/{clientId:guid}/program`: the 400/404 order above; loads the client (`Id` and `CoachId` = caller, gym-filtered), then the program with its exercises (`CoachId` = caller), then the client's existing states for those exercises. For each exercise it calls `engine.Start` and updates the row or inserts one (no Record), sets `ActiveProgramId`, and saves once (one `SaveChanges` = one transaction). Old-only rows are not loaded, so they stay untouched.
  - `GET /me/targets`: the caller's `ActiveProgramId`; `[]` when null; otherwise the program's exercises by `Position`, their states and the Catalogue names. `sets` from `engine.PlannedSets`, `parameters` the stored JSON parsed once, `target`/`record` the `decimal` columns.
- **Reuse.** `ProgramEndpoints.CatalogueNamesAsync` and `ProgramResponse.ParseParameters` became `internal` instead of being copied.
- **Data.** `ClientExerciseState`, `User.ActiveProgramId`, the `PlatesDbContext` configuration and the migration `20261205152311_AddExerciseStatesAndActiveProgram` as described above; not regenerated.

### Result

`dotnet build` 0 warnings; `dotnet test` 390/390 green (engine `ExerciseStartTests` 5, `ProgramAssignmentTests` 30, the `OpenApiTests` test, the three changed `PermissionTests` rows; every earlier test unchanged). No test was changed during implementation.

### Pitfalls found

- An `HttpResponseMessage` body from the test server can be read only once ("Cannot access a closed Stream"): `AssertSameProblemAsync` reads each body once and checks the detail itself.
- A test helper method named `Parameters(...)` clashes with the nested `Parameters` record (CS0102); it is `StartingAt(decimal)`.
- Setup assignments go through `AssignSucceedsAsync` (asserts 204), so a broken endpoint fails at the right step, not later in `SetStateAsync` ("Sequence contains no elements").
- `SetStateAsync` writes `{"failureCount":n}` directly; `numeric(5,1)` returns 74 as 74.0 (equal as `decimal`).
- "Failed executing DbCommand" in the test log is normal: the migrations-history query on an empty database and existing duplicate-user tests.
- Line endings: new files written with the Write tool come out LF; convert to CRLF (a Python byte replace) and check with `file`. Git Bash `sed -i` strips CRs.
