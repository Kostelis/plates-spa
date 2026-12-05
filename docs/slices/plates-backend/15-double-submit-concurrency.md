# 15: Double submit and concurrency

**What to build:** a client on a bad connection can resubmit a workout safely: the same workout ID returns the saved result and never progresses twice, also when both requests arrive at once. Two different workouts racing on the same exercise state cannot both progress.

**Blocked by:** 14 (Workout submit).

**Status:** todo

**Branch:** before any change, create `double-submit-concurrency` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation:
  - resubmitting a saved workout ID returns the same outcomes as the first response, without running the engine: states, Records and the workout count are unchanged;
  - a resubmit with the same ID but a different body (other sets or date) returns the saved result unchanged; nothing is updated;
  - the same workout sent in parallel (e.g. 8 requests, one ID): every response is a success with the same outcomes, the state progressed once, one workout saved, no 500;
  - two different workouts sent in parallel for the same client and exercise: one succeeds, the other gets 409 with a Lithuanian `detail` (text shown with the tests); the state progressed once; no 500;
  - the idempotency lookup is scoped to the caller: client X reusing client Y's workout ID (same Gym) gets their own workout processed as a new workout, never Y's saved result, and Y's workout is unchanged;
  - cross-gym: a client of gym A submitting a workout ID already saved in gym B never receives gym B's result and gym B's workout is unchanged.
- [ ] Unique key: (client user ID, workout ID), a unique index; the workout's own primary key is a server-generated ID. The lookup filters by the caller's user ID from the JWT and runs through the gym filter, so it can only find the caller's own workouts. Since a client belongs to one Gym, the key is also unique per Gym.
- [ ] Parallel same-ID submits: the insert that loses on the unique key reads the winner's saved result and returns it (no 500, no second progression).
- [ ] Guard order: a same-ID loser always gets the saved result, never the concurrency token's 409. EF Core does not guarantee statement order within one `SaveChanges`, so the loser could otherwise hit the state's token before the workout's unique key. Either insert the workout row first (its own `SaveChanges` inside the transaction), so the loser waits on the unique index and gets 23505 before touching any state, or, on a token conflict, check whether the caller's workout ID is now saved and return it. The implementer picks one and states which in the slice notes; the parallel same-ID test covers it.
- [ ] Concurrency token on the exercise state row (e.g. PostgreSQL `xmin`); a conflict rolls back the whole workout and returns 409.
- [ ] Status codes are fixed with the tests (e.g. 201 for a new workout, 200 for a replayed one) and documented in the OpenAPI document.
- [ ] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Notes

- Spec: "Resubmitting a saved workout ID returns the saved result without running the engine." The body of a resubmit is not compared with the saved one (author, 2026-12-05).
- The parallel tests are checked like slice 11's lock test: they must fail with the unique key or the concurrency token removed.
- Known limitation from slice 13 (deferred, author 2026-12-05): two simultaneous assignments (`PUT /clients/{clientId}/program`) for the same client can both insert the same new exercise state row; the unique `(ClientId, ExerciseId)` index turns the second into a 500. The concurrency token on the state row guards updates, not inserts, so it does not cover this; decide here whether to handle it (e.g. catch the unique violation and return 409) or leave it documented.
