# 12: Exercise catalogue and program creation

**What to build:** the Catalogue exercises exist in every environment, and any Gym user can list them. A coach creates a program: a name and a list of Catalogue exercises, each with its Progression scheme (double progression) and its parameters (sets, rep range, starting weight, Increment, Deload percentage, Failure limit). Invalid parameters are refused with Lithuanian errors, all of them at once. The coach sees the programs they created, and only those.

This is the step 4 tracer: the first gym-owned entity after users, the first scheme data in `jsonb`, and the permission flags the next slices extend.

**Blocked by:** None (can start immediately).

**Status:** todo

**Branch:** before any change, create `exercise-catalogue-programs` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation:
  - `GET /exercises` as owner, coach and client returns the seeded catalogue (at least squat and bench press, the section 7 exercises); no token → 401; the administrator (no Gym) → 403;
  - a coach creates a program with squat 3 × 5–8 (+5 kg) and bench 3 × 6–10 (+2.5 kg) → 201; `GET /programs` returns it with its exercises and parameters as sent;
  - Deload percentage and Failure limit left out → stored as 10 % and 2;
  - every parameter error is returned at once, each tied to its exercise: Increment not a multiple of 2.5 kg, min reps > max reps, reps outside 1–50, sets < 1, starting weight negative, above 500 kg or not in 0.5 kg steps, Deload percentage outside (0, 1), Failure limit < 1;
  - an unknown exercise ID, the same exercise twice, an empty exercise list, an empty name and an unknown scheme key → 400;
  - an owner without the coach role → 403; an owner who is also coach can create a program; a client → 403;
  - a coach sees only their own programs: another coach's program in the same Gym is not listed;
  - gym isolation: gym B's programs never appear in gym A's `GET /programs`; the catalogue is the same for both.
- [ ] Catalogue: a global, not gym-owned list seeded by a migration (spec, account decision 5), changed only by new migrations. Custom exercises stay deferred.
- [ ] Program: gym-owned (`TenantId` + the existing gym filter through `IGymOwned`, no new filter code), created by and belonging to one coach. Program exercise: Catalogue exercise, `SchemeKey`, `jsonb` Parameters (clarified rule 7). A new scheme needs no migration.
- [ ] The API checks the request against the same limits the engine's parameter constructor enforces, before building the parameters; the constructor's guards stay a last safety net (spec, Progression schemes). The parameter limits come from the engine, not from copies in the API.
- [ ] New `Permission` flag(s) for program management, granted to the coach role; checked with the existing `RequirePermission`.
- [ ] Lithuanian errors in ProblemDetails, each with its exercise. The Increment text: „Prieaugis turi būti 2,5 kg kartotinis“. Other texts are shown to the author with the tests.
- [ ] OpenAPI document lists both endpoints.
- [ ] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Notes

- Visibility (author's decision C, 2026-12-05): a program is visible to and assignable by the coach who created it only. An owner who is also coach acts as a coach; an owner without the coach role gets 403.
- Editing a program (`PUT /programs/{id}`) is deferred (author's decision B, 2026-12-05; roadmap and spec mark it).
