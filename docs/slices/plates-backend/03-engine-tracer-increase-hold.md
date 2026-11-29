# 03: Engine tracer: Increase and Hold

**What to build:** the progression engine takes a program exercise's scheme key and parameters (JSON), the client's current state and the logged sets, and returns the next Target, decision code, Lithuanian reason, Failure counter and Record. This slice makes the Increase and Hold paths work end to end through `ProgressionEngine`, with the full scheme structure in place.

**Blocked by:** 02 (Weight value type).

**Status:** done

**Branch:** before any change, create `engine-increase-hold-tracer` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation: section 3 scenario 1 (60 × 8, 8, 8 → 65 kg, Increase, counter 0, Record 76,0) and scenario 2 (60 × 8, 8, 6 → 60 kg, Hold, Record unchanged at 76,0), Hold rounding (61 × 8, 8, 6 → 60 kg), records skip sets above 12 reps, a 1-rep set counts as its weight, record rounding to the nearest 0.1 kg (away from zero), no existing Record → the estimate becomes the Record.
- [ ] `IProgressionScheme` (non-generic: key, planned set count from parameters, decision from JSON parameters and state); abstract `ProgressionSchemeBase<TParameters, TState>` pipeline: deserialize → `Decide` → rounding → records → serialize state.
- [ ] `sealed DoubleProgressionScheme` builds a `[Flags] SetEvaluation` with `|=` from LINQ lambdas and decides with a `switch` expression; Base weight is the lowest logged weight.
- [ ] `DoubleProgressionParameters` with defaults (Deload percentage 0.10, Failure limit 2), named arguments in tests, constructor guards (Increment multiple of 2.5 kg, 1 ≤ min ≤ max ≤ 50, sets ≥ 1, Deload percentage between 0 and 1, Failure limit ≥ 1); `DoubleProgressionState`.
- [ ] Rounding down to 2.5 kg for every Target in its own class.
- [ ] `OneRepMaxFormula` delegate with Epley as the default lambda; `RecordCalculator` applies the 12-rep cutoff, the 1-rep rule and rounding, uses `var (weight, reps) = set;` and `Max`, and `??` / `?.` for a missing Record.
- [ ] `LoggedSet` `readonly struct` with a hand-written `Deconstruct`; an exercise log built with a `params` factory.
- [ ] `DecisionCode` enum and `DecisionTexts` with an explicit static constructor that fills a `Dictionary<DecisionCode, string>` with the agreed Lithuanian sentences and throws if a code has no text.
- [ ] `ProgressionEngine` takes `IEnumerable<IProgressionScheme>` and lazily builds a `Dictionary<string, IProgressionScheme>` with `??=`; an unknown key throws.
- [ ] Engine still has no NuGet packages; `dotnet build` and `dotnet test` pass.
- [ ] Homework rows 1, 5 (Increase/Hold part), 8, 9, 10, 11, 13 (registry and texts), 15, 16, 18, 19, 20, 21 (parts reached here) filled in with their tests.

## Deviations

- `ExerciseState` has no Target (spec lists it as an engine input): double progression decides from the logged sets only, so nothing uses it yet. Add it when a scheme needs it. Agreed with the author.
- `DoubleProgressionParameters` also rejects an Increment of 0 (0 is a multiple of 2,5 kg but would never progress). Agreed with the author.
- Failed workouts are not decided yet: `DoubleProgressionScheme.Decide` throws `NotSupportedException` for them until slice 04 replaces that arm. Agreed with the author.
- The scheme state is the only owner of the Failure counter: the base reads it through an abstract `FailureCount(TState)` to fill the outcome (review finding).
- `ProgressionEngine.Progress` throws `ArgumentException` when the log is for another exercise than the program exercise (review question 2, agreed with the author).
- `ProgressionEngine.Progress` throws `ArgumentException` for a log without sets: a skipped exercise never reaches the engine (clarified rule 9, agreed with the author).
