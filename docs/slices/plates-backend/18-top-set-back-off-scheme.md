# 18: Top set with back-off sets scheme (section 4 check)

**What to build:** the design document's section 4 check. A second progression scheme, "top set with back-off sets" („Sunkiausia serija ir lengvesnės serijos“): set 1 at 3–5 reps, 2 sets at 85 % of its weight for 8–10 reps; the weight increases when the first set reaches 5 reps. It is added with only new files and one registration line; existing classes, the database schema, the endpoints and the validator stay unchanged; every earlier test passes; at least 3 new tests pass (spec, user stories 31–32; Progression schemes; Testing Decisions).

**Blocked by:** 17 (Demo data seeding) and the `step-5-slices` docs branch, both merged, so the branch is cut from the final `main` and its diff is the section 4 evidence on its own.

**Status:** not started

**Branch:** before any change, create `top-set-back-off-scheme` from an up-to-date `main`. **The branch is never merged**, so `main` keeps one scheme. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge. The implementation notes and this doc's status updates are committed on the scheme branch; afterwards a separate docs-only branch and PR on `main` sets this slice to "done (branch `top-set-back-off-scheme`, never merged by design)" and updates the roadmap row.

- [ ] Tests first, shown to the author and approved before implementation (at least: engine Increase, Hold, Failure → Deload and Limit; API create + assign + submit with the new key):
  - engine, Increase: top set reaches 5 reps and no Failure applies → Base weight + Increment, Increase, counter 0;
  - engine, Hold: no Failure applies and the top set has 3–4 reps → Base weight, Hold, counter 0;
  - engine, Failure → Deload: a Failure (each cause at least once: fewer sets than planned, top set below 3 reps, a back-off set below 8 reps) → Base weight, Failure, counter + 1; at the Failure limit (2) → Base weight × (1 − 0,10), rounded down to 2,5 kg, Deload, counter 0;
  - engine, Limit: an Increase above 500 kg → 500 kg, Limit (the cap in this scheme's `Decide`, before rounding; clarified rule 8);
  - engine, parameters: defaults filled in; invalid parameters return Lithuanian errors (texts shown with the tests); planned sets = 1 + back-off sets;
  - API: `POST /programs` with `schemeKey` `top-set-back-off` → 201 with the stored parameters, defaults filled in; invalid parameters → 400 with the scheme's errors; `PUT /clients/{id}/program` → `GET /me/targets` shows the starting weight and 3 planned sets; `POST /workouts` → the expected decision, the next Target in the following `GET /me/targets`; a fourth set is rejected by the existing validator (rule 1, clarified rule 3).
- [ ] **Parameters** (`TopSetBackOffParameters`, typed, stored in the existing `jsonb` column): top set reps min 3 / max 5; back-off sets 2; back-off percentage 0,85; back-off reps min 8 / max 10; starting weight; Increment; Deload percentage 0,10; Failure limit 2. Defaults follow section 4; the checks and their Lithuanian texts live in the scheme's own `CheckParameters`, reusing the shared limits (`SetLimits`) where they apply.
- [ ] **State** (`TopSetBackOffState`, in the existing `jsonb` `SchemeState`): the Failure counter.
- [ ] **Rules** (author, 2026-12-06). Base weight = the first (top) set's logged weight; Target = the top set's weight. Checked in this order, as in double progression:
  - **Failure** when fewer sets than planned were logged (rule 5), or the top set is below its min (3), or any back-off set is below its min (8): counter + 1; at the Failure limit → Base × (1 − Deload percentage), **Deload**, counter 0; else Base, Failure.
  - **Increase** when no Failure applies and the top set reaches its max (5): Base + Increment; above 500 kg → 500 kg, **Limit**; counter 0.
  - **Hold** otherwise (no Failure, top set below 5): Base, counter 0.
  - Rounding (rule 6) and Records (rule 7, over all sets, back-off sets included) come from the shared pipeline unchanged.
- [ ] **Back-off weight:** not stored, not checked and not computed anywhere (no current use). For a later client page: 85 % of the top Target, rounded down to 2,5 kg (100 kg → 85 kg; 92,5 kg → 77,5 kg). `GET /me/targets` already returns the Target and the parameters, so no endpoint change is needed then either.
- [ ] **One registration line** in `Program.cs`. No other change to an existing file in `src/` or `tests/`: new engine and API tests and any test helpers go in new files.
- [ ] **Two existing engine tests stay as they are.** `ProgressionEngineTests` and `ExerciseStartTests` use `top-set-back-off` as an *unknown* key. They stay green because `DoubleProgression.NewEngine()` registers only `DoubleProgressionScheme`. Do not "fix" them.
- [ ] **Evidence for section 4:** `git diff --stat main...top-set-back-off-scheme -- src tests` shows only new files plus the one line in `Program.cs`; no new migration; `dotnet ef migrations has-pending-model-changes` reports none. Record the output in the implementation notes.
- [ ] Update this doc (Status, notes) on the scheme branch.
- [ ] `dotnet build` with 0 warnings and `dotnet test` all green; every earlier test unchanged.

## Known limitation of the section 4 check

The reason text comes from the shared `DecisionTexts` by decision code (`ProgressionSchemeBase`), so this scheme's reasons are the double progression sentences. Its Increase reads „Visose serijose pasiektas pakartojimų maksimumas – svoris didinamas.“, although only the top set must reach its max, and Hold and Failure speak of "every set". Scheme-specific texts would change existing classes, which section 4's success criterion forbids. Accepted by the author (2026-12-06) and recorded in the roadmap's decision log; a fix belongs to a later change of the shared pipeline, outside the section 4 check.
