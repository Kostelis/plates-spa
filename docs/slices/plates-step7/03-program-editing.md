# 03: Program editing (`PUT /programs/{id}`)

**What to build:** the coach who created a program edits it: name, parameters, added, removed and reordered exercises. Parameter changes keep every client's state; an added exercise gets a state for every client whose active program it is, in the same transaction. Account decision 4. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Program editing".

**Blocked by:** 01 (the 400 documentation type).

**Status:** done

**Branch:** before any change, create `step7-program-editing` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No new NuGet package, no migration.
- [x] Tests first, shown to the author and approved before implementation:
  - 200 with the `ProgramResponse`; name, order and parameters as sent;
  - a parameter change keeps each client's Target, Failure counter and Record; the next workout is decided with the new parameters;
  - an added exercise appears in `GET /me/targets` at its starting weight with no Record for every client on the program, and `POST /workouts` accepts it;
  - an added exercise for which the client has an older state (from an earlier program): Target = starting weight, Failure counter 0, Record kept;
  - a client whose active program is another one gets no state;
  - a removed exercise leaves Targets, its state row stays unchanged;
  - validation as for creation, every error at once (`exerciseIndex` per row);
  - another coach's program and a missing one → 404 „Programa nerasta“, nothing changed;
  - **gym isolation:** another Gym's coach → 404, nothing changed in either Gym;
  - the client role and an owner without the coach role → 403;
  - **race:** two simultaneous edits of the same program (`CommandGate`) → one 200, one 409 „Programa ką tik pakeista. Bandykite dar kartą.“, and the stored program equals the winner's body;
  - OpenAPI documents 200, 400 (`RequestErrorsProblemDetails`), 404 and 409.
- [x] Shares `CheckProgram` / `CheckExercise` with `Create`; program looked up first (creator coach, through the gym filter), then the body.
- [x] Exercise rows deleted and inserted again; added exercises (and a changed scheme key) get `engine.Start` states as `Assign` does; one `SaveChanges`.
- [x] Catch `DbUpdateConcurrencyException` and unique violations on `IX_ProgramExercises_ProgramId_Position`, `IX_ProgramExercises_ProgramId_ExerciseId` and `IX_ExerciseStates_ClientId_ExerciseId` (by constraint name, as `AssignmentEndpoints`) → 409, nothing saved.
- [x] Notes record: the scheme-key-change path is untestable on `main` (one scheme); the Stuck limitation for a reset exercise (spec).
- [x] Regenerate the client snapshot and generated file; `npm test` and `npm run build` still pass.
- [x] `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask the author before committing; show what will be committed.

## Implementation notes

- `PUT /programs/{programId}` is `ProgramEndpoints.Update`: the program is looked up first (creator coach, through the gym filter; another coach's, another Gym's and a missing one get the same 404 „Programa nerasta“), then the body is checked by `CheckRequest`, which `Create` now uses too (`CheckProgram` + `CheckExercise` per entry, every error at once). The body type stays `CreateProgramRequest` (author's decision: a rename would change the generated client).
- The old exercise rows are removed through the change tracker (not `ExecuteDelete`) and the new ones added, all in one `SaveChanges`. A second concurrent edit's DELETE then affects 0 rows (`DbUpdateConcurrencyException`) or its INSERT hits a program-exercise index; both, and a unique violation on the state index, are caught by constraint name → 409 „Programa ką tik pakeista. Bandykite dar kartą.“ (`ProgramEndpoints.ProgramEdited`). The index names are constants on `TrainingProgramExercise` (`ProgramPositionIndex`, `ProgramExerciseIndex`), set with `HasDatabaseName` to their existing names; `has-pending-model-changes` reports none, so no migration.
- Started exercises are those not in the old program, or kept with another scheme key. They start for every user whose `ActiveProgramId` is this program through `AssignmentEndpoints.StartExercisesAsync`, the loop moved out of `Assign` (author's decision), which `Assign` now calls for its one client: Target = starting weight, fresh scheme state, Record kept, missing rows added.
- **Not testable on `main`:** the scheme-key-change path (treated as removed and added, state reset, Record kept). `main` has one scheme, so no request can change a kept exercise's key to another valid one.
- **Known limitation (spec, no migration):** an added exercise reset from an older state keeps its latest saved outcome, so if that was Failure, Deload or Limit it counts as Stuck until its next workout, as slice 16's reassignment note.
- The race test holds both edits at `DELETE FROM "ProgramExercises"` with `CommandGate`; it passed five runs in a row.
- NSwag regenerated: the new method is `programsPUT`; because `/programs` now has two write methods, the create method was renamed `programs` → `programsPOST`. No client code called it yet.

## Deviations

- Three of the newly approved tests had test-side mistakes and were fixed with the author's approval (2026-12-09); no assertion about the endpoint changed:
  - `ProgramEditRaceTests`: the sorted status codes are `[OK, Conflict]` (200 before 409), not `[Conflict, OK]`.
  - `ProgramEditTests.StoredProgramAsync`: loads the exercise rows with `ToListAsync` and formats them in memory; EF could not translate the string interpolation to SQL.
  - `ProgramEditTests.Edit_Returns200…`: compares `CreatedAt` with the value from `GET /programs` read before the edit, since the create response carries the in-memory time (100 ns ticks) and PostgreSQL stores microseconds.
