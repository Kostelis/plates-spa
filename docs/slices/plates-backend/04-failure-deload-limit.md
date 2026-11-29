# 04: Failure, Deload and Limit

**What to build:** the engine handles failed workouts and the weight limit. A failed workout counts toward the Failure limit and keeps the weight (Failure); reaching the limit lowers the Target by the Deload percentage (Deload); a Target that would pass 500 kg is held at 500 kg (Limit).

**Blocked by:** 03 (Engine tracer: Increase and Hold).

**Status:** done

**Branch:** before any change, create `engine-failure-deload-limit` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation: section 3 scenario 3 (500 × 8, 8, 8 → 500 kg, Limit, counter 0, Record 633,3), scenario 4 (47,5 × 7, 5, 4 with counter 1 → 42,5 kg, Deload, counter 0, Record unchanged at 60,0), a first failure (counter 0 → Failure, counter 1, Target = Base weight), fewer sets than planned counts as a failure, Base weight 498 kg + 5 kg → 500 kg, Limit.
- [x] Failure counter stored in the scheme state and carried between calls; Deload is Base weight minus Base weight times the Deload percentage, then rounded down.
- [x] The 500 kg cap is applied in `Decide`, before rounding, as a `when` guard.
- [x] `switch` cases use `when` guards and combined patterns over `SetEvaluation` (`&` checks).
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.
- [x] Homework rows 5, 19 and 21 completed with their tests.
