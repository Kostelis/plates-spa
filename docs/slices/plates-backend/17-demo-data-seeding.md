# 17: Demo data seeding

**What to build:** a presenter starts the API in Development and the section 7 scenario is already there: one Gym, an owner who is also a coach, a client with the section 7 program and the earlier workout, its state computed by the engine. The presenter logs in as the client, logs today's workout, then logs in as the coach and sees both decisions (spec, user story 35; account decision 8).

**Blocked by:** none (step 4 is merged).

**Status:** not started

**Branch:** before any change, create `demo-seeding` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation (a factory variant with `DemoData:Password` set and a frozen clock, unless a test says otherwise):
  - after startup the demo coach and the demo client can log in with the configured password; the coach holds the owner and coach roles, the client's coach is the demo coach, and the Gym is on the 5-client plan;
  - the client's `GET /me/targets` shows squat 60 kg (Record 74,0) and bench 47,5 kg (Record 58,6); the coach's `GET /clients` lists the client with the section 7 program and a Stuck count of 1; `GET /clients/{id}/decisions` shows the one earlier workout (squat 60 kg Hold, counter 0, Record 74,0; bench 47,5 kg Failure, counter 1, Record 58,6), dated one day before the clock's date;
  - the second half of section 7 runs on the seeded data: the client logs squat 60 × 8, 8, 8 and bench 47,5 × 7, 5, 4 → squat 65 kg Increase, Record 76,0; bench 42,5 kg Deload; the coach sees both decisions with reasons; a workout with a 1000 kg set is rejected and changes nothing;
  - a second startup on the same database seeds nothing (still one demo Gym, one earlier workout) and logs that a Gym already exists;
  - no password configured → nothing seeded, a log line says why;
  - a password shorter than `User.MinPasswordLength` → startup fails with a clear message;
  - outside Development (e.g. Production) → nothing seeded, even with the password set;
  - the shared test factory (`PlatesApiFactory`) seeds nothing: no demo user exists in its database.
  - test setup: the seeder runs only when no Gym exists, and the shared `PlatesApiFactory` database holds other tests' gyms. So the seeding factory variant uses its own empty database (its own container, or a fresh database on the shared container), and the second-startup test starts a second host on that same database.
- [ ] **Trigger.** The seeder runs at startup, after migrations and the platform administrator bootstrap, only when all hold: the environment is Development; `DemoData:Password` is set; no Gym exists (checked with `IgnoreQueryFilters()`, a named gym filter bypass with its own test, spec account decision 6). A platform administrator alone does not make the database non-empty. Each skip is logged (no password; a Gym already exists).
- [ ] **Same code path as the endpoints.** `ProgramEndpoints.Create`, `AssignmentEndpoints.Assign` and `WorkoutEndpoints.Submit` become `internal`; the seeder calls them with a `GymContext` built for the seeded coach (create, assign) or client (submit), as `Section7ScenarioTests` does through HTTP. Any result other than the success result is an error. No state, Target, Record or outcome is written directly: the engine computes them. The Gym and both users are created directly (Gym row, `UserManager`, roles), since that is account setup, not progression state.
- [ ] **Seeded data.** One Gym on the 5-client plan; the demo coach (owner + coach roles, spec account decision 3) `treneris@plates.example`; the demo client `klientas@plates.example` with the demo coach as coach. Emails use the reserved `.example` domain and are fixed in code; names in Lithuanian. The section 7 program: squat 3 × 5–8, +5 kg, starting weight 60 kg; bench press 3 × 6–10, +2,5 kg, starting weight 47,5 kg (Deload percentage and Failure limit at their defaults). The earlier workout: squat 60 × 7, 6, 6; bench 47,5 × 7, 5, 4.
- [ ] **Dates.** The earlier workout's date is one day before the `TimeProvider`'s current date at startup (UTC offset); its `SubmittedAt` is the startup time, so the presenter's workout is the later one.
- [ ] **Password, no secret committed.** One password, `DemoData:Password`, for both demo users: a user secret outside Docker; `DEMO_PASSWORD` in `.env`, mapped to `DemoData__Password` in `docker-compose.yml`; a blank `DEMO_PASSWORD=` in `.env.example`. Missing → skip with a log; shorter than `User.MinPasswordLength` → fail fast at startup with a message naming the setting.
- [ ] **Never in tests.** `PlatesApiFactory` runs in Development, where the host loads Plates.Api's user secrets, so a presenter's secret would seed the test databases. The factory sets `UseSetting("DemoData:Password", "")` (one line); the test above checks it.
- [ ] **Partial seed.** `Submit` opens its own transaction, so the seed is not one transaction. A failure after the Gym is created stops startup with a message to reset the database (`docker compose down -v`); the next start would otherwise skip because a Gym exists.
- [ ] **README.** The `.env` table gets `DEMO_PASSWORD` (optional, Development only); the user secrets block gets `DemoData:Password`. A short presenter section: both emails, the password is the configured one, the flow (log in as the client → `GET /me/targets` → `POST /workouts` with squat 60 × 8, 8, 8 and bench 47,5 × 7, 5, 4 → log in as the coach → `GET /clients` and `GET /clients/{id}/decisions` → a 1000 kg set is rejected), and the reset (`docker compose down -v`).
- [ ] Update this doc (Status, notes) and the step 5 row of `docs/roadmap.md`.
- [ ] `dotnet build` with 0 warnings and `dotnet test` all green; earlier tests unchanged (the factory gets only the one line above).
