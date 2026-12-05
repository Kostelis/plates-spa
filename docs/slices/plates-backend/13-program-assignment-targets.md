# 13: Program assignment, current Targets and Records

**What to build:** a coach assigns one of their programs to one of their own clients. The client then sees today's Target and their Record for every exercise of the program, so the workout form can be pre-filled. A client has one active program; assigning a new one replaces the old.

**Blocked by:** 12 (Exercise catalogue and program creation).

**Status:** todo

**Branch:** before any change, create `program-assignment-targets` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation:
  - the coach assigns a program to their client; the client's `GET /me/targets` lists every exercise of the program with name, sets, rep range, Target = starting weight and no Record;
  - a client with no active program gets an empty list (not an error);
  - reassignment, three separate tests on an exercise both programs contain, after its state has changed (Target, Failure counter and Record set directly in the database):
    - the Target becomes the new program's starting weight;
    - the Failure counter becomes 0;
    - the Record carries over unchanged;
  - after reassignment, exercises only in the old program are no longer listed; exercises only in the new program start fresh (starting weight, counter 0, no Record);
  - a coach cannot assign another coach's program, nor assign to another coach's client in the same Gym; an owner without the coach role → 403; a client cannot assign;
  - `GET /me/targets` as a coach or owner without the client role → 403;
  - gym isolation: a coach of gym A cannot assign gym B's program or assign to gym B's client (same response as a missing ID, so it reveals nothing); gym B's states never appear in gym A's Targets.
- [ ] Exercise state is per client and exercise, not per program: Target and Record columns, `jsonb` SchemeState (Failure counter), gym-owned (clarified rule 7). It survives a program change, which is how the Record carries over (spec, account decision 4).
- [ ] Assignment: one active program per client. Assigning sets the active program and, for every exercise of the new program, sets Target = starting weight and resets the scheme state (counter 0); the Record stays if a state already exists, else none. One transaction.
- [ ] A missing or foreign program or client → 404 with a Lithuanian `detail`; texts shown with the tests.
- [ ] Permission flags: assignment for the coach role; viewing own Targets for the client role.
- [ ] Weights in responses are numbers of kg (`decimal`), not formatted strings.
- [ ] `dotnet build` and `dotnet test` pass; earlier tests unchanged.
