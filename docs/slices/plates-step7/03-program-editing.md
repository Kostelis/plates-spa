# 03: Program editing (`PUT /programs/{id}`)

**What to build:** the coach who created a program edits it: name, parameters, added, removed and reordered exercises. Parameter changes keep every client's state; an added exercise gets a state for every client whose active program it is, in the same transaction. Account decision 4. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Program editing".

**Blocked by:** 01 (the 400 documentation type).

**Status:** not started

**Branch:** before any change, create `step7-program-editing` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No new NuGet package, no migration.
- [ ] Tests first, shown to the author and approved before implementation:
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
- [ ] Shares `CheckProgram` / `CheckExercise` with `Create`; program looked up first (creator coach, through the gym filter), then the body.
- [ ] Exercise rows deleted and inserted again; added exercises (and a changed scheme key) get `engine.Start` states as `Assign` does; one `SaveChanges`.
- [ ] Catch `DbUpdateConcurrencyException` and unique violations on `IX_ProgramExercises_ProgramId_Position`, `IX_ProgramExercises_ProgramId_ExerciseId` and `IX_ExerciseStates_ClientId_ExerciseId` (by constraint name, as `AssignmentEndpoints`) → 409, nothing saved.
- [ ] Notes record: the scheme-key-change path is untestable on `main` (one scheme); the Stuck limitation for a reset exercise (spec).
- [ ] Regenerate the client snapshot and generated file; `npm test` and `npm run build` still pass.
- [ ] `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask the author before committing; show what will be committed.

## Implementation notes

(Filled in while the slice is built.)
