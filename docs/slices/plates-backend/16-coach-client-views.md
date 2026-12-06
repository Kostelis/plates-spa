# 16: Coach client views and the section 7 scenario

**What to build:** a coach sees their own clients with how many exercises each is Stuck on, and a client's decisions with codes and reasons, so they no longer calculate loads by hand. The section 7 demo scenario runs end to end through the API.

**Blocked by:** 14 (Workout submit).

**Status:** done (branch `coach-client-views`, not merged)

**Branch:** before any change, create `coach-client-views` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation:
  - `GET /clients` lists the coach's own clients (name, active program or none, Stuck count); another coach's clients in the same Gym are not listed;
  - Stuck count: a client's exercises whose latest decision is Failure, Deload or Limit count; Increase and Hold do not; an exercise with no workout yet does not;
  - only the active program's exercises count: after reassignment, an exercise of the replaced program whose latest decision was Failure no longer counts;
  - `GET /clients/{id}/decisions` returns the client's workouts, newest first, each with date and, per exercise, name, Target, decision code, Lithuanian reason, Failure counter and Record;
  - another coach's client, a missing client and gym B's client → 404 with the same body; an owner without the coach role → 403; a client → 403;
  - gym isolation: gym B's clients, workouts and decisions never appear in gym A's views;
  - section 7 demo scenario (spec, Testing Decisions): the client has squat 3 × 5–8 (+5 kg) and bench 3 × 6–10 (+2,5 kg) and one earlier workout (squat 60 × 7, 6, 6 → Record 74,0; bench 47,5 × 7, 5, 4 → Failure, counter 1, Record 58,6). `GET /me/targets` shows 60 kg and 47,5 kg; the client logs squat 60 × 8, 8, 8 and bench 47,5 × 7, 5, 4 → squat 65 kg Increase, Record 76,0; bench 42,5 kg Deload; the coach sees both decisions with reasons and a Stuck count of 1; a workout with a 1000 kg set is rejected and changes nothing.
- [x] Stuck (glossary, spec decision 7) is computed from the latest saved outcome per exercise of the client's active program, in one place, used by the list.
- [x] The reason text comes from the engine's `DecisionTexts` by code, not stored twice in different words.
- [x] Permission flag for viewing client progress, granted to the coach role.
- [x] The section 7 scenario sets up its earlier workout through the API (assign, submit), not by writing states directly, so step 5's demo seeding can follow the same path.
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.
