# 14: Workout submit

**What to build:** the client submits a whole workout (all logged sets of the exercises they did) and gets back, for every logged exercise, the next Target, the decision code, the Lithuanian reason, the Failure counter and the Record. Invalid input is rejected with every error and nothing is saved.

**Blocked by:** 13 (Program assignment, current Targets and Records).

**Status:** todo

**Branch:** before any change, create `workout-submit` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation:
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
- [ ] Flow (section 3): load the caller's active program and states (gym filter) → negative-weight check → engine (rule 1 validation, then decisions) → on errors 400 with every error, nothing saved → save the workout (client-generated ID, date, logged sets), the per-exercise outcomes (Target, code, Failure counter, Record), the updated states and Records in one transaction → return the outcomes.
- [ ] "Not in the program" means the client's active program: the endpoint passes only that program to the engine.
- [ ] "Now" for the future-date check comes from the `TimeProvider` the API registers (clarified rule 5); tests use the existing test clock.
- [ ] Negative weight (author's decision A, 2026-12-05): the request carries weights as `decimal`; the endpoint checks for negatives before building engine input, because `Weight` cannot hold a negative value. The error is built by one new public engine method that returns a `ValidationError` (exercise ID, set number, text with the engine's own set ordinal), so the Lithuanian ordinal stays in one place. New engine tests cover that method (ordinal 1-osios, 3-iosios, 13-osios; the text); approved engine tests and `Weight` stay unchanged.
- [ ] Errors are one 400 ProblemDetails with the list of `{ exerciseId, setNumber, message }`, the same shape for the negative-weight check and for rule 1.
- [ ] New `Permission` flag for logging workouts, granted to the client role.
- [ ] Response weights are numbers of kg; the decision code is the English name (spec, Decision codes).
- [ ] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Notes

- **Negative weights are reported alone.** When any set has a negative weight, the response lists only the negative-weight errors (all of them); the other rule 1 errors appear on the next submit. Accepted by the author (decision A, 2026-12-05), because the engine validator cannot run without valid `Weight` values.
- Double submit and concurrent submits are slice 15; this slice may assume one submit per workout ID.
