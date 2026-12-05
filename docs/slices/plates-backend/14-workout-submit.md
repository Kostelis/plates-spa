# 14: Workout submit

**What to build:** the client submits a whole workout (all logged sets of the exercises they did) and gets back, for every logged exercise, the next Target, the decision code, the Lithuanian reason, the Failure counter and the Record. Invalid input is rejected with every error and nothing is saved.

**Blocked by:** 13 (Program assignment, current Targets and Records).

**Status:** done (branch `workout-submit`, not merged)

**Branch:** before any change, create `workout-submit` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation:
  - section 3 normal case through the API: squat 60 × 8, 8, 8 → 65 kg, Increase, counter 0, Record 76,0; `GET /me/targets` afterwards shows 65 kg and Record 76,0;
  - Hold, Failure and Deload each once through the API (the engine tests cover the rules; these check the stored state and the next workout's input);
  - section 3 error case: 60 × 8, 1000 × 8, 60 × 8 → 400 with „2-osios serijos svoris 1000 kg viršija 500 kg ribą“; Targets, states and Records unchanged and no workout saved;
  - several errors in one workout are all returned, each with its exercise and set number;
  - negative weight: a set of -5 kg → 400 with „2-osios serijos svoris -5 kg negali būti neigiamas“ (exercise and set number set); two negative sets in different exercises → both errors;
  - an exercise not in the client's active program → 400 „Pratimo nėra programoje“; an exercise of a replaced (old) program counts as not in the program;
  - a client with no active program → 400 with a Lithuanian `detail` (text shown with the tests); nothing saved;
  - a date in the future, according to the injected `TimeProvider` (the test clock), → 400; today → accepted;
  - a skipped exercise (left out) keeps its Target, Failure counter and Record; an exercise entry with zero sets → 400 „Pratime neatlikta nė viena serija“;
  - more sets than planned → 400 „Pratime atlikta 4 serijos, programoje numatytos 3“;
  - a coach or owner without the client role → 403; no token → 401;
  - gym isolation: a client of gym A logging gym B's exercise state is impossible: only the caller's own active program and states are read, and gym B's states are unchanged after gym A's workout.
- [x] Flow (section 3): load the caller's active program and states (gym filter) → negative-weight check → engine (rule 1 validation, then decisions) → on errors 400 with every error, nothing saved → save the workout (client-generated ID, date, logged sets), the per-exercise outcomes (Target, code, Failure counter, Record), the updated states and Records in one transaction → return the outcomes.
- [x] "Not in the program" means the client's active program: the endpoint passes only that program to the engine.
- [x] "Now" for the future-date check comes from the `TimeProvider` the API registers (clarified rule 5); tests use the existing test clock.
- [x] Negative weight (author's decision A, 2026-12-05): the request carries weights as `decimal`; the endpoint checks for negatives before building engine input, because `Weight` cannot hold a negative value. The error is built by one new public engine method that returns a `ValidationError` (exercise ID, set number, text with the engine's own set ordinal), so the Lithuanian ordinal stays in one place. New engine tests cover that method (ordinal 1-osios, 3-iosios, 13-osios; the text); approved engine tests and `Weight` stay unchanged.
- [x] Errors are one 400 ProblemDetails with the list of `{ exerciseId, setNumber, message }`, the same shape for the negative-weight check and for rule 1.
- [x] New `Permission` flag for logging workouts, granted to the client role.
- [x] Response weights are numbers of kg; the decision code is the English name (spec, Decision codes).
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Notes

- **Negative weights are reported alone.** When any set has a negative weight, the response lists only the negative-weight errors (all of them); the other rule 1 errors appear on the next submit. Accepted by the author (decision A, 2026-12-05), because the engine validator cannot run without valid `Weight` values.
- Double submit and concurrent submits are slice 15; this slice may assume one submit per workout ID.

## Implementation notes (2026-12-05)

### Approved decisions

- **`POST /workouts`** → **201**, no Location header (no `GET /workouts/{id}`); 200 stays free for slice 15's replay. Tag `Workouts`, `RequirePermission(Permission.LogWorkouts)`, in a new `src/Plates.Api/Workouts/WorkoutEndpoints.cs`, registered in `Program.cs` after `MapAssignmentEndpoints()`.
  - Request: `{ workoutId: Guid?, date: DateTimeOffset?, exercises: [{ exerciseId: Guid?, sets: [{ weight: decimal?, reps: int? }] }] }`. Everything nullable, so a missing value gets a Lithuanian text instead of a silent default (a missing weight must never be saved as a real 0 kg set).
  - Response: `{ workoutId, exercises: [{ exerciseId, target, code, reason, failureCount, record }] }`. `workoutId` echoes the client's ID; only logged exercises, in request order; `target`/`record` are `decimal` kg (`record` null when none); `code` is the English enum name (the existing `JsonStringEnumConverter`); `reason` = `DecisionTexts.For(code)`.
- **Check order** (the first failing step answers; nothing is saved on any failure):
  1. 401 no token / 403 without `LogWorkouts` (a coach or owner without the client role).
  2. Request shape, each a 400 `TypedResults.Problem(detail: …, statusCode: 400)` with one `detail` (the first failing check, in this order):
     - `workoutId` missing, null or `Guid.Empty` → „Nenurodytas treniruotės identifikatorius“
     - `date` missing or null → „Nenurodyta treniruotės data“
     - `exercises` missing, null or empty → „Treniruotėje nėra nė vieno pratimo“
     - an entry that is `null`, or its `exerciseId` missing, null or `Guid.Empty` → „Nenurodytas pratimas“
     - a set that is `null`, or its `weight` or `reps` missing or null → „Serijoje nenurodytas svoris arba pakartojimų skaičius“ (no ordinal)
     - `sets: null` is **not** a shape error: it counts as zero sets, so the engine returns „Pratime neatlikta nė viena serija“.
  3. No active program (`User.ActiveProgramId` null for the caller) → 400 detail „Jums nepriskirta programa“.
  4. Negative weights: when any set has `weight < 0`, return `RequestErrors.Problem` with **only** the negative-weight errors (all of them, in request order: exercise by exercise, set by set), each from `WorkoutValidator.NegativeWeight(exerciseId, setNumber, kg)` (decision A).
  5. Engine: `engine.Progress(new WorkoutInput(program, date, logs), states)`, where `program` is **only the active program's** exercises (`ToEngine` as in `AssignmentEndpoints`; it is private there, so make it `internal` or share it rather than copying) and `states` the caller's `ClientExerciseState` rows for those exercises (`ClientId == caller`, gym-filtered) mapped to `ExerciseState(Record → Weight?, SchemeState → parsed JsonElement)`. `result.Errors` non-empty → `RequestErrors.Problem(result.Errors)`.
  6. Save in **one `SaveChangesAsync`** (one transaction): the `Workout` with its exercises and sets, and every logged exercise's state updated from its `ProgressionOutcome`: `Target = outcome.Target.Kg`, `Record = outcome.Record?.Kg`, `SchemeState = outcome.SchemeState.GetRawText()`. Skipped exercises: no entry, state untouched.
- **Storage:**
  - `Workout`: `Id` server-generated PK (not the client's ID), `TenantId`, `ClientId`, `ClientWorkoutId` (**no index**; slice 15 adds the unique `(ClientId, ClientWorkoutId)`), `Date` = `DateOnly.FromDateTime(date.DateTime)` (the calendar date in the client's own offset, the date the engine checks; avoids Npgsql's non-zero-offset `timestamptz` refusal), `SubmittedAt` = `TimeProvider.GetUtcNow()` (inject the DI `TimeProvider`).
  - `WorkoutExercise`: `Position` (0-based request order), `ExerciseId`, outcome `Target`, `Code` (stored as string), `FailureCount`, `Record`. No reason column.
  - `WorkoutSet`: `Number` (1-based), `Weight`, `Reps`.
  - Every row gets the caller's `TenantId` (from `GymContext`, as `AssignmentEndpoints` does).
- **Errors:** make `RequestErrors.Problem` generic: `Problem<TError>(IReadOnlyList<TError> errors)`. Slice 12's calls infer `RequestError` and keep the same JSON; the workout endpoint passes the engine's `ValidationError` list directly (serializes as `{ exerciseId, setNumber, message }`). No API copy of the record. Slice 12's tests stay unchanged.
- **Engine:** `public static ValidationError WorkoutValidator.NegativeWeight(Guid exerciseId, int setNumber, decimal kg)` → `new(exerciseId, setNumber, $"{SetName(setNumber)} svoris {Lithuanian.FormatKg(kg)} negali būti neigiamas")`; throws `ArgumentOutOfRangeException` when `kg >= 0`. Move the private `DoubleProgressionScheme.FormatKg` (`(kg < 0 ? "-" : "") + Weight.FromKg(Math.Abs(kg)).ToString("G", Lithuanian.Culture)`) to `internal static string FormatKg(decimal kg)` on `Lithuanian`; the scheme calls it there. Output unchanged; no approved engine test changes. `Weight` unchanged.
- **Permission:** `LogWorkouts = 256`, granted to the client role in `RolePermissions`. `PermissionTests`: only the `client` row of `EachRoleGetsItsFlags` changed (approved); `AUserWithSeveralRolesGetsTheFlagsOfEach` (owner + coach) unchanged.
- **New Lithuanian texts (approved):** the five shape/no-program texts above and the engine's „{n}-osios/-iosios serijos svoris -5 kg negali būti neigiamas“.

### Deviations

- **Approved test corrected (author's permission, 2026-12-05):** `TheWorkoutIsStored_WithTheClientIdTheDateTheSetsAndTheOutcome_InTheCallersGym` logs 60 × 8, 60 × 8, 62,5 × 8 and expected the stored Record 76,0. Under rule 7 the best set is 62,5 × 8: 62,5 × (1 + 8/30) = 79,17 → 79,2. Only that expected value changed (76.0 → 79.2); the 62,5 kg set and the rest of the test stay. No other test changed.

### What was built

- **Engine.** `WorkoutValidator.NegativeWeight(exerciseId, setNumber, kg)` returns the `ValidationError` with the validator's own set ordinal; `kg >= 0` throws `ArgumentOutOfRangeException`. `FormatKg` moved from `DoubleProgressionScheme` (private) to `Lithuanian` (`internal static`), unchanged; the scheme's parameter errors call it there and their tests pass unchanged. `Weight` and the approved engine tests are unchanged.
- **Permissions.** `RolePermissions`: the client role gets `LogWorkouts`.
- **Errors.** `RequestErrors.Problem<TError>(IReadOnlyList<TError>)`: slice 12's calls infer `RequestError` (same JSON); the workout endpoint passes the engine's `ValidationError` list directly.
- **Endpoint.** `src/Plates.Api/Workouts/WorkoutEndpoints.cs`, registered in `Program.cs` after `MapAssignmentEndpoints()`. `POST /workouts` runs the check order above: `TryRead` (first missing value → one `detail`; otherwise the request in a non-null form that every later step reads), the caller's `ActiveProgramId` (gym-filtered `Users`), the negative-weight errors, then `engine.Progress` with only the active program's exercises (`AssignmentEndpoints.ToEngine`, now `internal`) and the caller's own state rows (tracked, so they are updated in place; `SchemeState` parsed from the row as stored). A valid workout adds the `Workout` with its `WorkoutExercise` outcomes and `WorkoutSet`s (`ToWorkoutExercise`), then, as a separate step, updates the state of each exercise in `result.Outcomes`; one `SaveChangesAsync` writes it all. The response is built from the saved `WorkoutExercise` rows (`reason` = `DecisionTexts.For(code)`), so slice 15's replay can build it the same way.
- **Data.** `Workout`, `WorkoutExercise`, `WorkoutSet`, their `PlatesDbContext` configuration and the migration `20261205162952_AddWorkouts` as written before the tests; not regenerated. After review, every weight and Record column uses the named `WeightPrecision`/`WeightScale` (`numeric(5,1)`); `dotnet ef migrations has-pending-model-changes` confirms no model change.

### Result

`dotnet build` 0 warnings; `dotnet test` 447/447 green (engine `NegativeWeightTests` 9, `WorkoutSubmitTests` 47, the new `OpenApiTests` test, the changed `PermissionTests` client row; every earlier test unchanged).

### Pitfalls found

- **Fixture setup.** `SeedGymAsync` gives owner, coach and client but no program. The tests create programs through `POST /programs` and assign through `PUT /clients/{id}/program`, so a state row exists for every exercise of the active program; the engine needs a state for every logged, in-program exercise.
- **Clock and date.** The future-date check compares calendar dates in the request's own offset, so +14:00 and -12:00 versions of "now" are both today. `Workout.Date` must come from `date.DateTime` (local), not `UtcDateTime`, or the +14 test fails; storing a `DateOnly` also avoids Npgsql refusing a non-zero-offset `timestamptz`.
- **Setting state directly.** `SetStateAsync` writes `{"failureCount":n}`; the endpoint reads `SchemeState` from the row, never resets it. `numeric(5,1)` returns 74 as 74.0 (equal as `decimal`).
- **Tuple assertions** mixing `decimal` and `decimal?` need an explicit `(decimal?)` cast, or `Assert.Equal` cannot infer `T`.
- **Response bodies** from the test server can be read only once; the helpers read each body once.
- **"Failed executing DbCommand" / `UserNameIndex` duplicates** in the test log are normal (migrations-history query on an empty database, the existing duplicate-user tests).
- **Migrations:** `dotnet ef migrations remove` needs a running database; without one, delete the migration files and `git checkout` the snapshot instead.
- **Line endings:** files written with the Write tool come out LF; convert to CRLF with a Python byte replace and check with `file`. Never `sed -i` (strips CRs).
