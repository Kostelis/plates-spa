# 05: Workout validation

**What to build:** before any scheme runs, a logged workout is checked as a whole (rule 1). Invalid input returns every error at once, each with the exercise and set it belongs to and a Lithuanian message; nothing is decided.

**Blocked by:** 03 (Engine tracer: Increase and Hold).

**Status:** done

**Branch:** before any change, create `workout-input-validation` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation: section 3 scenario 5 (60 × 8, 1000 × 8, 60 × 8 → rejected with „2-osios serijos svoris 1000 kg viršija 500 kg ribą“), reps below 1 and above 50, weight not in 0.5 kg steps, exercise not in the program, more sets than planned („Pratime atlikta 4 serijos, programoje numatytos 3“), an exercise entry with zero sets („Pratime neatlikta nė viena serija“, clarified rule 9), a future date, several errors returned together.
- [x] `WorkoutValidator.TryValidate(input, out IReadOnlyList<ValidationError> errors)`; call sites use `out var`; no validation exception.
- [x] Each `ValidationError` has a nullable ExerciseId, a nullable SetNumber and a Lithuanian Message.
- [x] Exercise membership via a `HashSet<Guid>` of the program's exercise IDs; planned set count asked from the exercise's scheme, so the validator has no double-progression knowledge.
- [x] Checks use property and relational patterns (e.g. reps `< 1 or > 50`); errors collected in a `List<ValidationError>`.
- [x] The 500 kg limit is one shared value: a small static class next to `TargetRounding` (e.g. `LoadLimit.Max = Weight.FromKg(500m)`), not on `Weight`, since Records go above 500 kg. The validator checks against it and formats „… viršija 500 kg ribą“ from it; `DoubleProgressionScheme` replaces its private `TargetLimit` with it. Rule 3 caps the Target at the rule 1 limit, so the two must not drift apart (agreed in the slice 04 review).
- [x] Current time from an injected `TimeProvider` (tests use a fixed time).
- [x] `ProgressionEngine` runs validation first and returns the errors instead of outcomes when there are any.
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.
- [x] Homework rows 13 (`HashSet`, `List`), 17 (`TryValidate`) and 21 (validation patterns) completed with their tests.

## Deviations

- **Duplicate exercise entry rejected** („Pratimas treniruotėje įrašytas kelis kartus“): not in the slice; without it a workout could produce two outcomes for one exercise. Approved with the tests.
- **`SetLimits` instead of `LoadLimit`** (review follow-up): one static class holds every rule 1 limit (`MinReps`, `MaxReps`, `MaxKg`, `WeightStepKg`, `MaxWeight`). `DoubleProgressionParameters` guards against `MinReps`/`MaxReps`, the scheme caps at `MaxWeight`, and the Limit reason text is built from `MaxWeight`, so no copy of a limit can drift. `MaxKg` is a constant because relational patterns need one.
- **Per-exercise `ProgressionEngine.Progress` is `internal`** (review follow-up), visible to the engine tests only, so callers cannot skip rule 1.
- **Program membership is its own check** (review follow-up): an empty entry for an exercise not in the program reports both errors; test `AnEmptyEntryForAnExerciseNotInTheProgramReportsBothErrors`.
- **"Not in the future" compares calendar dates** in the client's own offset, not instants, so clock skew does not reject a real workout. Approved with the tests.
