# 12: Exercise catalogue and program creation

**What to build:** the Catalogue exercises exist in every environment, and any Gym user can list them. A coach creates a program: a name and a list of Catalogue exercises, each with its Progression scheme (double progression) and its parameters (sets, rep range, starting weight, Increment, Deload percentage, Failure limit). Invalid parameters are refused with Lithuanian errors, all of them at once. The coach sees the programs they created, and only those.

This is the step 4 tracer: the first gym-owned entity after users, the first scheme data in `jsonb`, and the permission flags the next slices extend.

**Blocked by:** None (can start immediately).

**Status:** done (branch `exercise-catalogue-programs`, not merged)

**Branch:** before any change, create `exercise-catalogue-programs` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation:
  - `GET /exercises` as owner, coach and client returns the seeded catalogue (at least squat and bench press, the section 7 exercises); no token → 401; the administrator (no Gym) → 403;
  - a coach creates a program with squat 3 × 5–8 (+5 kg) and bench 3 × 6–10 (+2.5 kg) → 201; `GET /programs` returns it with its exercises and parameters as sent;
  - Deload percentage and Failure limit left out → stored as 10 % and 2;
  - every parameter error is returned at once, each tied to its exercise: Increment not a multiple of 2.5 kg, min reps > max reps, reps outside 1–50, sets < 1, starting weight negative, above 500 kg or not in 0.5 kg steps, Deload percentage outside (0, 1), Failure limit < 1;
  - an unknown exercise ID, the same exercise twice, an empty exercise list, an empty name and an unknown scheme key → 400;
  - an owner without the coach role → 403; an owner who is also coach can create a program; a client → 403;
  - a coach sees only their own programs: another coach's program in the same Gym is not listed;
  - gym isolation: gym B's programs never appear in gym A's `GET /programs`; the catalogue is the same for both.
- [x] Catalogue: a global, not gym-owned list seeded by a migration (spec, account decision 5), changed only by new migrations. Custom exercises stay deferred.
- [x] Program: gym-owned (`TenantId` + the existing gym filter through `IGymOwned`, no new filter code), created by and belonging to one coach. Program exercise: Catalogue exercise, `SchemeKey`, `jsonb` Parameters (clarified rule 7). A new scheme needs no migration.
- [x] The API checks the request against the same limits the engine's parameter constructor enforces, before building the parameters; the constructor's guards stay a last safety net (spec, Progression schemes). The parameter limits come from the engine, not from copies in the API.
- [x] New `Permission` flag(s) for program management, granted to the coach role; checked with the existing `RequirePermission`.
- [x] Lithuanian errors in ProblemDetails, each with its exercise. The Increment text: „Prieaugis turi būti 2,5 kg kartotinis“. Other texts are shown to the author with the tests.
- [x] OpenAPI document lists both endpoints.
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Notes

- Visibility (author's decision C, 2026-12-05): a program is visible to and assignable by the coach who created it only. An owner who is also coach acts as a coach; an owner without the coach role gets 403.
- Editing a program (`PUT /programs/{id}`) is deferred (author's decision B, 2026-12-05; roadmap and spec mark it).

## Deviations

- **The parameter check lives in the engine, not the API** (approved by the author, 2026-12-05). Design document section 4 (a new scheme needs "only new files and one registration line", checked through the API) wins over the slice's "the API checks the request": a double-progression check in the program endpoint would make the step 5 scheme change that endpoint. The parameter limits therefore come from the engine by construction; the API reads none of them.
  - `IProgressionScheme.TryCreateParameters(JsonElement input, out JsonElement parameters, out IReadOnlyList<string> errors)`: checks a coach's parameter JSON; when valid, `parameters` is the normalized JSON to store (defaults filled in), else `errors` lists every problem in Lithuanian.
  - `ProgressionSchemeBase` implements it: calls a new abstract `CheckParameters(JsonElement input, out TParameters? parameters)` and, when there are no errors, serializes the typed parameters with `JsonSerializerOptions.Web` (the options `Read<T>` uses).
  - `DoubleProgressionScheme.CheckParameters`: reads the input into a private record, collects every error, then builds `new DoubleProgressionParameters(...)`; the constructor guards stay the last safety net.
  - `ProgressionEngine.HasScheme(string schemeKey)` (the keys of the schemes registered in DI, through the existing lazy dictionary; no hard-coded string) and `ProgressionEngine.TryCreateParameters(schemeKey, input, out parameters, out errors)` (unknown key throws, like `Scheme`; the API calls `HasScheme` first).
  - Four new public constants on `DoubleProgressionParameters`: `MinSets = 1`, `MinFailureLimit = 1`, `DefaultDeloadPercentage = 0.10m`, `DefaultFailureLimit = 2`; the constructor's guards and default values use them, with the existing `SetLimits.MinReps`, `MaxReps`, `MaxKg`, `WeightStepKg` and `TargetRounding.PlateStepKg`.
  - New constructor guard: starting weight at most `SetLimits.MaxKg` and in `SetLimits.WeightStepKg` steps, so the safety net covers what the check refuses. Approved engine tests only use 40, 47,5 and 60 kg and stay unchanged; new engine tests are in `DoubleProgressionParameterCheckTests.cs`.

## Implementation notes (handoff, 2026-12-05)

### Decisions approved in review

- **Strict input reader.** `CheckParameters` reads the input with its own `JsonSerializerOptions`: `NumberHandling = Strict` (`"sets": "3"` is an error; `Web` would allow reading from strings), `UnmappedMemberHandling = Disallow` (a typo like `failureLimt` is text 12, not a silently stored default), case-insensitive property names, camelCase. It reads into a private record with `required` members (a missing field is text 12) and **plain `decimal`s** for `startingWeight` and `increment`, not `Weight` (`Weight.FromKg(-5)` throws, so texts 5 and 8 could never be produced). A non-object or undefined `JsonElement` is text 12. The normalized output is written with `JsonSerializerOptions.Web`, so `Read<T>` keeps working.
- **DI.** `AddSingleton<IProgressionScheme, DoubleProgressionScheme>()` and `ProgressionEngine` registered with the DI `TimeProvider` (so `Clock.Freeze` applies in slice 14).
- **Errors.** One shared error record plus a ProblemDetails helper: one 400 `application/problem+json` with `errors: [{ exerciseIndex, exerciseId, message }]`. `exerciseIndex` is the 0-based list index (it tells two entries apart when the same exercise is sent twice; the error goes on the later entry); program-level errors have both null. Order: program-level first, then each exercise in list order, parameter errors in parameter order. An unknown scheme key means that entry's parameters are not checked. Slice 14 reuses the record and adds `setNumber`.
- **Wire contract.** `GET /exercises` → `[{ id, name }]`. `POST /programs` `{ name, exercises: [{ exerciseId, schemeKey, parameters }] }` → 201 without a Location header (no `GET /programs/{id}`), body = the created program; the name is trimmed. `GET /programs` → the caller's own programs, newest first: `[{ id, name, createdAt, exercises: [{ exerciseId, exerciseName, schemeKey, parameters }] }]`, exercises in the order sent, parameters normalized.
- **Catalogue.** Six exercises with fixed IDs in `CatalogueExercises` (`b8a4e1f0-2c3d-4e5f-8a9b-0c1d2e3f4a01`–`06`: Pritūpimas, Spaudimas gulint, Mirties trauka, Spaudimas stovint, Štangos trauka pasilenkus, Priekinis pritūpimas). `GET /exercises` sorts **in memory with an lt-LT culture** (`CultureInfo.GetCultureInfo("lt-LT")` in the API; the engine's `Lithuanian` is internal), because the database collation is not Lithuanian.
- **Permissions.** `ManagePrograms = 16` (coach) for `POST` and `GET /programs`; `ViewCatalogue = 32` (client, coach, owner) for `GET /exercises`, so the administrator gets 403. Both use `RequirePermission`.
- **`PermissionTests`.** Only the expected-flag arguments of `EachRoleGetsItsFlags` and `AUserWithSeveralRolesGetsTheFlagsOfEach` changed, with the author's approval; nothing else in that file.

### Approved Lithuanian texts

From the engine (each tied to its exercise; numbers in lt-LT format; a negative number is written with a plain hyphen):

1. „Serijų skaičius turi būti bent 1“
2. „Mažiausias pakartojimų skaičius 0 turi būti nuo 1 iki 50“
3. „Didžiausias pakartojimų skaičius 51 turi būti nuo 1 iki 50“
4. „Mažiausias pakartojimų skaičius 9 negali būti didesnis už didžiausią 8“ (only when both are within 1–50)
5. „Pradinis svoris -5 kg negali būti neigiamas“
6. „Pradinis svoris 505 kg viršija 500 kg ribą“
7. „Pradinis svoris 60,3 kg turi būti nurodytas 0,5 kg tikslumu“
8. „Prieaugis turi būti didesnis už 0 kg“ (0 or negative)
9. „Prieaugis turi būti 2,5 kg kartotinis“
10. „Mažinimo dydis turi būti didesnis už 0 ir mažesnis už 1 (0,1 = 10 %)“
11. „Nesėkmių riba turi būti bent 1“
12. „Netinkami schemos parametrai“ (not a JSON object, missing, a required field missing, a wrong type, an unknown property)

From the API:

13. „Programos pavadinimas negali būti tuščias“
14. „Programos pavadinimas negali būti ilgesnis nei 200 simbolių“
15. „Programoje turi būti bent vienas pratimas“
16. „Pratimo nėra kataloge“
17. „Pratimas programoje nurodytas kelis kartus“
18. „Nežinoma progresijos schema“

Added after the review (author, 2026-12-05), from the engine:

19. „Serijų skaičius 11 viršija 10 ribą“ (the numbers from the value and `MaxSets`; text 1 is unchanged)

### Current state

Green (2026-12-05): `dotnet build` without warnings, `dotnet test` 348/348 (156 engine, 192 API); no test changed. After the review fixes: 354/354 (159 engine, 195 API); the approved additions are listed under "Review (2026-12-05)", no existing row changed. Before implementation it was red, approved by the author: 31 engine tests (`DoubleProgressionParameterCheckTests.cs`) and 31 API tests (`ExerciseCatalogueTests.cs`, `ProgramTests.cs`, the new `OpenApiTests` test, the changed `PermissionTests` rows) fail; every earlier test passes. In place on branch `exercise-catalogue-programs` (uncommitted):

- engine stubs: the new `IProgressionScheme.TryCreateParameters` member, and `ProgressionSchemeBase.TryCreateParameters`, `ProgressionEngine.HasScheme` and `ProgressionEngine.TryCreateParameters`, which throw `NotImplementedException` (`CheckParameters` and the constants do not exist yet);
- entities `Exercise`, `TrainingProgram`, `TrainingProgramExercise` (the last two `IGymOwned`), `CatalogueExercises`, the `PlatesDbContext` configuration and the migration `AddCatalogueAndPrograms` (seeds the six exercises);
- fixture helpers `AddCoachAsync(gym)` and `AddRoleAsync(user, role)`;
- `Permission.ManagePrograms` and `Permission.ViewCatalogue` declared, not yet granted in `RolePermissions`.

Do not change any test.

### Further deviations (implementation, 2026-12-05)

- `CheckParameters` returns the error list: `IReadOnlyList<string> CheckParameters(JsonElement input, out TParameters? parameters)`. Text 12 is a protected constant on `ProgressionSchemeBase` (`MalformedParameters`), since every scheme refuses JSON that does not fit; texts 1–11 stay in `DoubleProgressionScheme`.
- Numbers in the texts come from the shared constants (`MinSets`, `SetLimits`, `TargetRounding.PlateStepKg`, `MinFailureLimit`); integers are formatted invariant, weights in lt-LT with a plain hyphen for a negative value. Texts 8 („0 kg“) and 10 („0 ir … 1 (0,1 = 10 %)“) are fixed: their bounds are not constants. Text 14 is built from `TrainingProgram.MaxNameLength`.
- `POST /programs` checks every entry fully: an unknown or repeated exercise still gets its scheme and parameter errors; only an unknown scheme skips the parameter check. A `null` entry in `exercises` gets texts 16 and 18 with `exerciseId` null; a missing or null `exerciseId` gets text 16 with `exerciseId` null (`Guid?` in the request); a non-GUID string stays the framework's 400; a missing `schemeKey` is text 18.
- Catalogue names (for both endpoints' `exerciseName` and the existence check) are read as one dictionary of the whole Catalogue: it is global and a few migration-seeded rows.
- The ProblemDetails helper is `RequestErrors.Problem(errors)` in `src/Plates.Api/Errors/RequestError.cs`, next to the `RequestError` record (`RequestError.OfRequest(message)` for program-level errors).

### Review (2026-12-05)

`/review-changes origin/main` ran on commit `b8f6067`. The author's answers and the fixes:

- **Set ceiling:** `DoubleProgressionParameters.MaxSets = 10`, used by the check (text 19) and the constructor guard. 10 because the approved `WorkoutValidationTests` builds a 10-set program. New tests: engine rows for sets 11 (text 19) and sets 10 (accepted), `ConstructorRejectsMoreSetsThanTheCeiling`; API theory cases "too many sets", "missing exercise id" and "null exercise id".
- **An unknown or repeated exercise still gets its parameter errors:** kept (above).
- **`exerciseId` is `Guid?`:** missing and null both give text 16 with `exerciseId` null, instead of a zero GUID or a framework 400.
- **`Create` split:** `CheckProgram(name, entries)` and `CheckExercise(index, entry, catalogue, seen, engine, tenantId)`, which returns the entry's errors or the program exercise to store; the error order is unchanged. `CheckExercise` takes `tenantId` as well, so it sets `TenantId` in the initializer; the after-the-fact `ForEach` is gone, and `tenantId` and `coachId` are read at the top of `Create`.
- **Bound constants:** `IncrementAboveKg = 0`, `DeloadPercentageAbove = 0`, `DeloadPercentageBelow = 1` (all exclusive), used by both the check and the constructor guard; the class remark now names every constant source. Text 8 is built from `IncrementAboveKg` (same wording); text 10 stays fixed.
- **Nits:** the formatter `Kg` is now `FormatKg`; the entity uses the checked ID, not `entry.ExerciseId` again.

### Remaining steps

1. Engine: `CheckParameters` with the strict reader and texts 1–12, the four constants, the starting-weight guard, the base's serialization, `HasScheme` and `TryCreateParameters`.
2. API: DI registration, the shared error record and ProblemDetails helper, `GET /exercises`, `POST` and `GET /programs` (texts 13–18), the role grants in `RolePermissions`.
3. `dotnet build` and the full `dotnet test`.
4. Review (`/review-changes`).
5. Spec note on the "Progression schemes" line (approved): the parameter check lives with each scheme in the engine.
6. Slice status `done`; roadmap step 4 row: 12 done, 13 next.
7. Commit proposal, shown to the author for approval.
