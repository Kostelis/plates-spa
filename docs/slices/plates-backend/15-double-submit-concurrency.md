# 15: Double submit and concurrency

**What to build:** a client on a bad connection can resubmit a workout safely: the same workout ID returns the saved result and never progresses twice, also when both requests arrive at once. Two different workouts racing on the same exercise state cannot both progress.

**Blocked by:** 14 (Workout submit).

**Status:** done (branch `double-submit-concurrency`, not merged)

**Branch:** before any change, create `double-submit-concurrency` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation:
  - resubmitting a saved workout ID returns the same outcomes as the first response, without running the engine: states, Records and the workout count are unchanged;
  - a resubmit with the same ID but a different body (other sets or date) returns the saved result unchanged; nothing is updated;
  - the same workout sent in parallel (e.g. 8 requests, one ID): every response is a success with the same outcomes, the state progressed once, one workout saved, no 500;
  - two different workouts sent in parallel for the same client and exercise: one succeeds, the other gets 409 with a Lithuanian `detail` (text shown with the tests); the state progressed once; no 500;
  - the idempotency lookup is scoped to the caller: client X reusing client Y's workout ID (same Gym) gets their own workout processed as a new workout, never Y's saved result, and Y's workout is unchanged;
  - cross-gym: a client of gym A submitting a workout ID already saved in gym B never receives gym B's result and gym B's workout is unchanged.
- [x] Unique key: (client user ID, workout ID), a unique index; the workout's own primary key is a server-generated ID. The lookup filters by the caller's user ID from the JWT and runs through the gym filter, so it can only find the caller's own workouts. Since a client belongs to one Gym, the key is also unique per Gym.
- [x] Parallel same-ID submits: the insert that loses on the unique key reads the winner's saved result and returns it (no 500, no second progression).
- [x] Guard order: a same-ID loser always gets the saved result, never the concurrency token's 409. EF Core does not guarantee statement order within one `SaveChanges`, so the loser could otherwise hit the state's token before the workout's unique key. Either insert the workout row first (its own `SaveChanges` inside the transaction), so the loser waits on the unique index and gets 23505 before touching any state, or, on a token conflict, check whether the caller's workout ID is now saved and return it. The implementer picks one and states which in the slice notes; the parallel same-ID test covers it.
- [x] Concurrency token on the exercise state row (e.g. PostgreSQL `xmin`); a conflict rolls back the whole workout and returns 409.
- [x] Status codes are fixed with the tests (e.g. 201 for a new workout, 200 for a replayed one) and documented in the OpenAPI document.
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Notes

- Spec: "Resubmitting a saved workout ID returns the saved result without running the engine." The body of a resubmit is not compared with the saved one (author, 2026-12-05).
- The parallel tests are checked like slice 11's lock test: they must fail with the unique key or the concurrency token removed.
- Known limitation from slice 13 (deferred, author 2026-12-05): two simultaneous assignments (`PUT /clients/{clientId}/program`) for the same client can both insert the same new exercise state row; the unique `(ClientId, ExerciseId)` index turns the second into a 500. The concurrency token on the state row guards updates, not inserts, so it does not cover this; decide here whether to handle it (e.g. catch the unique violation and return 409) or leave it documented. **Closed in this slice** (author, 2026-12-05): handled with 409, see decision 6 below.

## Implementation notes (2026-12-05)

### Approved decisions

1. **Check order of `POST /workouts`.** Missing or empty workout ID → 400 „Nenurodytas treniruotės identifikatorius“ first; then the **replay lookup**; then the rest of the shape check (`TryRead`), „Jums nepriskirta programa“, negative weights and the engine, as in slice 14. So a resubmit returns the saved result whatever its body, even an incomplete one, and even if the program changed or was removed since. The lookup: `db.Workouts` with `Exercises` (ordered by `Position`), `AsNoTracking`, `ClientId == caller` (JWT) and the gym filter, so another client's or Gym's workout with the same ID is never found. Replay → **200** `WorkoutResponse.From(saved)`; a new workout → **201** (no Location header, as in slice 14).
2. **Guard order: option 1.** After the engine: an explicit transaction (Read Committed; there is no retry strategy, so a user transaction is safe); `Add(workout)` → `SaveChanges` (the workout INSERT first); then the state changes → `SaveChanges`; then commit. A concurrent same-ID request waits on the unique index and fails there with 23505 before it touches any state, so it always gets the saved result, never the token's 409. Why not option 2 (look for the workout after a token conflict): at that moment the winner may not have committed yet, so the check can miss it and answer a wrong 409. The catch checks `SqlState == UniqueViolation` **and** `ConstraintName == Workout.ClientWorkoutIdIndex`; it rolls back, clears the change tracker, reloads the winner's workout and answers 200.
3. **Concurrency token: `xmin`.** `ClientExerciseState.Version` (`uint`) with `.IsRowVersion()`: Npgsql 10.0.4's `NpgsqlPostgresModelFinalizingConvention.ProcessRowVersionProperty` maps a `uint` row version to the system column `xmin` (`UseXminAsConcurrencyToken` no longer exists). A token conflict (`DbUpdateConcurrencyException`) rolls back the whole workout → **409** „Tuo pačiu metu išsaugota kita treniruotė. Pateikite treniruotę dar kartą.“ The rolled-back workout's ID is free again, so a resubmit runs against the new state.
4. **Migration `20261205185258_AddWorkoutIdempotencyIndex`.** Creates the unique index `IX_Workouts_ClientId_ClientWorkoutId` and drops `IX_Workouts_ClientId` (the FK index, now covered by the composite one). The C# file also holds EF's `AddColumn("xmin")` operation, but Npgsql generates no SQL for a system column: `dotnet ef migrations script` from `AddWorkouts` shows only the DROP INDEX, the CREATE UNIQUE INDEX and the history row. A comment in the migration says so. Earlier migrations untouched.
5. **Index names are constants.** `Workout.ClientWorkoutIdIndex` and `ClientExerciseState.ClientExerciseIndex` are both set with `HasDatabaseName(...)` and compared by the 23505 catches, so renaming an index cannot silently break a catch. The state index keeps its name (no migration change).
6. **Assignment races handled (closes slice 13's known limitation).** In `Assign`, a 23505 on `IX_ExerciseStates_ClientId_ExerciseId` (constraint name checked; two first assignments inserting the same row) and a `DbUpdateConcurrencyException` (two reassignments, or an assignment and a workout, updating the same row; new with the token) both answer **409** „Kliento programa ką tik pakeista. Bandykite dar kartą.“ Nothing is saved (one `SaveChanges`, one transaction).
7. **OpenAPI.** `POST /workouts` lists 200, 201, 400 and 409 (`Results<Ok<…>, Created<…>, ProblemHttpResult>` plus `.ProducesProblem(400)` and `.ProducesProblem(409)`); `PUT /clients/{clientId}/program` adds `.ProducesProblem(409)`.
8. **Test gate.** `tests/Plates.Api.Tests/Infrastructure/CommandGate.cs`, a `DbCommandInterceptor` on `ReaderExecutingAsync` and `NonQueryExecutingAsync` (EF sends `INSERT … RETURNING` as a reader). `Arm(sqlFragment, count)` holds every command containing the fragment until `count` have arrived, so every request has done its reads before any of them writes; after 10 s it throws (it never releases on its own); disposing the handle disarms it. Registered by the test factory with `services.ConfigureDbContext<PlatesDbContext>(o => o.AddInterceptors(Gate))`; no production change. Requests also start together behind a `TaskCompletionSource` barrier.

### What was built

- **Data.** `Workout.ClientWorkoutIdIndex`, `ClientExerciseState.ClientExerciseIndex`, `ClientExerciseState.Version` (xmin); `PlatesDbContext` configures the unique workout index, the row version and the state index name; the migration above. `dotnet ef migrations has-pending-model-changes`: none.
- **`WorkoutEndpoints`.** The check order of decision 1, `FindSavedAsync`, the transaction of decision 2, the 409 of decision 3, the OpenAPI metadata.
- **`AssignmentEndpoints`.** The 409 of decision 6.
- **Tests.** `WorkoutResubmitTests` (10: replay without the engine, different body ×2, incomplete body, program replaced, no active program, 8 parallel same-ID, 2 parallel different workouts + the loser's resubmit, same-Gym and cross-gym ID reuse); `ProgramAssignmentRaceTests` (2: first assignments gated on `INSERT INTO "ExerciseStates"`, reassignments gated on `UPDATE "ExerciseStates"`); `OpenApiTests` +1 (exactly 200, 201, 400, 409). The factory gets the `Gate` property and its registration. Every earlier test unchanged.

### Result

`dotnet build` 0 warnings; `dotnet test` 460/460 green (447 earlier + 13 new).

**The parallel tests fail with each guard removed** (5 runs each, every file restored after each check; checked with a script that patches one file, builds, runs the one test 5 times and restores it):

| Guard removed | Test | Result |
|---|---|---|
| unique index (`CreateIndex` skipped in the migration) | 8 parallel same-ID | failed 5/5: one 201 and no 500, but 0 of the expected 7 replays (200); every loser hit the token instead |
| token (`Version` mapped to `xmin` without the concurrency check; `PendingModelChangesWarning` ignored for the run) | 2 parallel different workouts | failed 5/5: both 201 (lost update) |
| `Assign`'s catch | first assignments | failed 5/5: a 500, 23505 on `IX_ExerciseStates_ClientId_ExerciseId` |
| `Assign`'s catch | reassignments | failed 5/5: a 500, `DbUpdateConcurrencyException` |

Before the implementation, the first-assignment test's 500 was the 23505 on `IX_ExerciseStates_ClientId_ExerciseId` (from the log), not the gate's timeout.

### Pitfalls found

- **Removing the token for a check.** `.IsConcurrencyToken(false)` alone is a model change, so `MigrateAsync` throws `PendingModelChangesWarning` at startup and the test fails for the wrong reason. Without the token, Npgsql's convention also stops mapping `Version` to `xmin` (42703 „column e.Version does not exist“). A valid check maps `xmin` explicitly (`HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate()`) and ignores the warning for the run only.
- **`dotnet test` from another folder** falls back to VSTest (`global.json` selects Microsoft.Testing.Platform), so `--project`/`--filter-method` are rejected. Run from the repository root. Filter one test with `--filter-method "*Name*"`.
- **A workout racing an assignment** gets the workout's 409 text („Tuo pačiu metu išsaugota kita treniruotė…“), although the other writer was an assignment; the advice (submit again) still holds.
- **Line endings:** a Python text-mode rewrite turns CRLF into LF; edit bytes, then check with `file`.
