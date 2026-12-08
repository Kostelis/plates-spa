# Plates: backend spec

Source of truth: the design document (`Plates_projektavimo_dokumentas.md`). This spec covers the backend (C#) part of its full scope (section 2), in its planned order (section 7), and must not diverge from it. The Angular client is the next session's work; this spec only makes the API ready for it. Where the document is silent, decisions come from `CLAUDE.md` (clarified rules) and the grilling session on `csharp-homework.md`; points the document leaves open were settled by grilling and are listed under Account and catalogue decisions. Vocabulary: `GLOSSARY.md`. Course feature map: `csharp-homework.md`.

## Problem Statement

Coaches send programs as spreadsheets or messages and adjust each client's load by hand. Clients write results in phone notes or not at all (UX course survey: 2 of 3 respondents use no dedicated app), so they do not remember what they lifted last time. Gyms have no single place to manage their coaches and clients. The backend is also the author's C# course homework, so it must show 21 listed language features where they serve the domain, each easy for the teacher to find and covered by a test.

## Solution

Plates is a SaaS platform for gyms and coaches. Each gym (or self-employed coach) has its own account whose data no other gym can see. The owner invites coaches by link and coaches invite their clients, within the client limit of the gym's plan. A coach creates a program and assigns it to a client. The client logs a workout, starting from the engine's Targets; the progression engine then decides the next Target for every exercise with a decision code and reason, and detects new Records. The coach sees every client's decisions and who is stuck. A platform administrator manages gym accounts and plans by hand (no payments). A second progression scheme can be added later with only new files and one registration line.

## User Stories

### Client

1. As a client, I want to see today's Target for every exercise in my program, so that I do not have to remember what I lifted last time.
2. As a client, I want an API that returns my current Targets, so that the workout form (next session) can be pre-filled and logging is fast.
3. As a client, I want to submit all sets of a workout at once, so that the next Targets are calculated from the whole workout.
4. As a client, I want the next Target and a reason for every exercise right after submitting, so that I understand why the weight went up, stayed or went down.
5. As a client, when I reach the top of the rep range in every planned set, I want the Target to go up by the Increment (Increase), so that I progress steadily.
6. As a client, when I reach the minimum but not the maximum in every set, I want the Target to stay at my Base weight (Hold), so that I can keep building reps.
7. As a client, when I miss the minimum in a set or do fewer sets than planned, I want that counted as a failure but the weight kept (Failure), so that one bad day does not punish me.
8. As a client, when I fail as many workouts in a row as the Failure limit, I want the Target lowered by the Deload percentage (Deload), so that I can recover.
9. As a client, I want every Target rounded down to a multiple of 2.5 kg, so that I can always load it with real plates.
10. As a client, I want to see my Records, and a new Record when a set's estimated one-rep max beats the previous one, so that I see my strength improve.
11. As a client, I want sets above 12 reps ignored for Records and a single-rep set counted as its weight, so that my Record stays honest.
12. As a client, when my workout has errors, I want all of them listed with the exercise and set they belong to, and nothing saved, so that I can fix them in one go.
13. As a client, I want impossible input rejected (more than 500 kg, weight not in 0.5 kg steps, fewer than 1 or more than 50 reps, more sets than planned, an exercise not in my program, a future date), so that typos do not corrupt my progress.
14. As a client on a bad connection, I want a resubmitted workout to return the same result without progressing twice, so that a double tap does not raise my weights.
15. As a client, I want to join my gym through an invitation link, so that I get my program without a manual setup.
16. As a client, I want weights formatted with a Lithuanian decimal comma (62,5 kg) wherever the backend formats them, so that numbers read naturally.

### Coach

17. As a coach, I want to create a program with exercises and per-exercise parameters (sets, rep range, starting weight, Increment, Deload percentage, Failure limit), so that the rules fit each client.
18. As a coach, I want the Deload percentage and Failure limit to default to 10 % and 2, so that I only change them when needed.
19. As a coach, I want an Increment that is not a multiple of 2.5 kg refused with a Lithuanian error, so that Targets stay loadable.
20. As a coach, I want to assign a program to my client, so that the client starts from the starting weights with no failures and no Record.
21. As a coach, I want to see each client's decisions with reasons and codes, so that I no longer calculate loads by hand.
22. As a coach, I want to see which clients are stuck (Failure, Deload, Limit), so that I can step in.
23. As a coach, I want to see when automatic progression stopped at 500 kg (Limit), so that I decide the next step myself.
24. As a coach, I want to see only my own clients, so that each client has exactly one coach.

### Gym owner

25. As a gym owner, I want to invite coaches by link (and coaches to invite their clients), so that onboarding needs no manual accounts.
26. As a gym owner, I want inviting a client beyond my plan's client limit (5, 30 or unlimited) refused, so that the plan is respected.
27. As a gym owner, I want my gym's data invisible to every other gym, so that our data stays private.
28. As a gym owner, I want the gym taken only from the signed-in user's token, never from the request, so that nobody can write into another gym.

### Platform administrator

29. As a platform administrator, I want to manage gym accounts, so that I can onboard and support gyms.
30. As a platform administrator, I want to change a gym's plan by hand, so that plans work without payments in the prototype.

### Platform and modifiability

31. As the platform maintainer, I want to add a new progression scheme without changing existing classes or the database schema, so that existing gyms' behaviour cannot change by accident.
32. As the platform maintainer, I want the "top set with back-off sets" scheme added on a separate branch with only new files and one registration line, all earlier tests passing and at least 3 new tests, so that modifiability is proven.
33. As a developer, I want `docker compose up` to start PostgreSQL and the API (the client joins next session), so that the environment is the same everywhere.
34. As a developer, I want the API to publish a complete OpenAPI document, so that next session's Angular client can be generated from it with NSwag.
35. As a presenter, I want demo data with the section 7 scenario, so that I can demonstrate the prototype.

### Course homework

36. As the student, I want each of the 21 required language features used in real domain code, so that the code does not look padded.
37. As the teacher, I want a table pointing to each feature's type, member and covering test, so that I can check each one quickly.
38. As the teacher, I want `IEquatable<T>`, `IComparable<T>` and `IFormattable` implemented by hand, so that the implementation is visible.

## Implementation Decisions

### Solution and stack (section 5)

- C# and .NET 10; ASP.NET Core Web API with ASP.NET Core Identity and JWT; EF Core with global query filters per gym; PostgreSQL (`jsonb` for scheme data); xUnit; Docker Compose. The API publishes an OpenAPI document for the NSwag-generated client of the next session.
- Projects: the engine class library (no EF Core, no ASP.NET, no NuGet packages), the Web API (references the engine), engine unit tests and API integration tests. `docker compose up` starts PostgreSQL and the API. The Angular client is added next session.
- Weights and one-rep maxes are `decimal`. Code in English; user-facing texts in Lithuanian.

### Gym context and accounts (section 5, step 3 of section 7)

- Roles: client, coach, owner, platform administrator. A self-employed coach has their own gym account.
- The gym context middleware takes user, role and gym only from the JWT, never from the request body or route.
- Every gym-owned entity has a `TenantId` and an EF Core global query filter from the first entity onward.
- Owners invite coaches by link; coaches invite clients by link. Each client has exactly one coach, the one who invited them.
- Plan client limits: 5, 30 or unlimited; inviting a client beyond the limit is refused. The administrator changes plans by hand; no payments.
- Role permissions use a `[Flags] Permission` enum checked with `(granted & required) == required` (homework #19).
- Every API endpoint has a gym isolation test before merge (section 7 risk).

### Weight value type

- `readonly struct` storing decimal kg; never negative (throws `ArgumentOutOfRangeException`); no 500 kg cap (Records can exceed it); `default` is 0 kg.
- Hand-written `IEquatable<Weight>` (type pattern in `Equals(object?)`, `GetHashCode`, `==`, `!=`) and `IComparable<Weight>`; relational operators delegate to `CompareTo`. No `record`.
- Operators: `Weight + Weight` (Base weight + Increment), `Weight - Weight`, `Weight * decimal`; deload is Base weight minus Base weight times the Deload percentage. No `decimal * Weight`.
- `IFormattable`, case-insensitive formats: `"G"`/null/empty → trailing zeros trimmed plus ` kg`; `"N"` → number only; `"LB"` → pounds (1 lb = 0.45359237 kg), 1 decimal, `MidpointRounding.AwayFromZero`, suffix ` lb`. Unknown format throws `FormatException`. Separator follows the provider; null provider means current culture.
- `TryParse(string?, IFormatProvider?, out Weight)`: trim, strip an optional `kg` suffix (any case) with an explicitly typed `Range` variable, trim, parse with `NumberStyles.AllowDecimalPoint` (no thousands separators, so en-US `62,5` is not 625 kg). Rejects null, empty, negative, `lb`, thousands separators and garbage.

### Workout input and validation (rule 1)

- `LoggedSet` is a `readonly struct` (Weight, reps) with a hand-written `Deconstruct`. An exercise's sets are built with a `params` factory.
- `WorkoutValidator.TryValidate(input, out errors)` runs at workout level before any scheme and collects every error; each `ValidationError` has nullable ExerciseId, nullable SetNumber and a Lithuanian Message. No validation exception; the API returns 400 with the list.
- Checks: reps 1–50; weight 0–500 kg in 0.5 kg steps; exercise in the program (`HashSet<Guid>`); no more sets than planned; date not in the future (`TimeProvider`). Fewer sets is valid and counts as a failure; an exercise entry with zero sets is rejected („Pratime neatlikta nė viena serija“), and a skipped exercise is left out of the workout with its state unchanged (clarified rule 9). Message wording as in section 3 („2-osios serijos svoris 1000 kg viršija 500 kg ribą“; „Pratime atlikta 4 serijos, programoje numatytos 3“).
- The planned set count comes from the exercise's scheme (the scheme reads it from its own parameters), so the validator stays scheme-agnostic and a new scheme needs no validator change (section 4).

### Progression schemes (section 4: strategy pattern)

- `IProgressionScheme` (non-generic): `Key`, planned set count from parameters, the parameter check for program creation (`TryCreateParameters`), and the decision for one exercise from logged sets, parameters (JSON), scheme state (JSON), Target and Record.
- `ProgressionSchemeBase<TParameters, TState>` (abstract): deserialize → abstract typed `Decide` → rounding (rule 6) → records (rule 7) → serialize state. Rules 1, 6 and 7 live in separate classes. A new scheme overrides `Decide` and defines its parameter and state types only.
- `DoubleProgressionScheme` (`sealed`): `[Flags] SetEvaluation` built with `|=`, then a `switch` expression with `when` guards:
  - all sets done, max reached → Base weight + Increment; above 500 kg → 500 kg, Limit; else Increase; counter 0.
  - all sets done, min reached → Base weight, Hold, counter 0.
  - otherwise counter + 1; at the Failure limit → Base weight minus the Deload percentage, Deload, counter 0; else Base weight, Failure.
  - The 500 kg cap is applied in `Decide`, before rounding.
- Base weight = the lowest logged set weight (rule 2).
- `DoubleProgressionParameters` (sets, min reps, max reps, starting weight, Increment, Deload percentage = 0.10, Failure limit = 2; named arguments at call sites). The constructor throws unless the Increment is a multiple of 2.5 kg, 1 ≤ min ≤ max ≤ 50, 1 ≤ sets ≤ 10 (`MaxSets`; „Serijų skaičius 11 viršija 10 ribą“), Deload percentage in (0, 1), Failure limit ≥ 1. It also throws unless the starting weight is at most 500 kg in 0.5 kg steps. Program creation returns these as Lithuanian validation errors: the parameter check lives with each scheme in the engine, not in the API (slice 12, approved 2026-12-05), so a new scheme needs no endpoint change (section 4). `ProgressionEngine.TryCreateParameters(schemeKey, input, …)` reads the coach's JSON strictly, checks it against the same constants the constructor uses, returns every error, and when valid the normalized JSON to store (defaults filled in); the constructor guards stay a last safety net; stored parameter JSON that fails to bind is a bug (500).
- `DoubleProgressionState` holds the Failure counter.
- `ProgressionEngine` receives all schemes from DI and lazily builds a `Dictionary<string, IProgressionScheme>` by key (`??=`); an unknown key throws. Adding a scheme is one DI registration line.
- Second scheme (section 4 check, separate branch): "top set with back-off sets": set 1 at 3–5 reps, 2 sets at 85 % of its weight for 8–10 reps; weight increases when the first set reaches 5 reps. Tested through the engine and the API, without Angular forms.

### Rounding and records (rules 6, 7)

- Every Target, including Hold and Failure, is rounded down to a multiple of 2.5 kg (61 kg → 60 kg).
- Custom delegate `OneRepMaxFormula(decimal weightKg, int reps)`, Epley as the default lambda, swappable.
- `RecordCalculator` around it: sets above 12 reps skipped; a 1-rep set counts as its weight; nearest 0.1 kg with `MidpointRounding.AwayFromZero`; best set via `Max`. No qualifying set or no improvement → Record unchanged; no Record yet → any qualifying estimate becomes the Record (`??`, `?.`).

### Decision codes and texts

- `DecisionCode`: Increase, Limit, Hold, Failure, Deload (Lithuanian names DIDINTI, RIBA, IŠLAIKYTI, NESĖKMĖ, MAŽINTI in the glossary). The API sends the English name.
- `DecisionTexts`: explicit static constructor fills a `Dictionary<DecisionCode, string>` and throws if any code lacks a text. Fixed sentences:
  - Increase: „Visose serijose pasiektas pakartojimų maksimumas – svoris didinamas.“
  - Limit: „Pasiekta 500 kg riba – automatinė progresija sustabdyta, sprendžia treneris.“
  - Hold: „Ne visose serijose pasiektas maksimumas – svoris nekeičiamas.“
  - Failure: „Ne visose serijose pasiektas minimumas – svoris nekeičiamas.“
  - Deload: „Pasiekta nesėkmių riba – svoris mažinamas.“

### Data model

- Gym-owned entities carry `TenantId` with a global query filter.
- Program exercise: `SchemeKey` plus `jsonb` Parameters.
- Exercise state (per client and exercise): Target and Record columns, `jsonb` SchemeState (Failure counter), concurrency token. On assignment: Target = starting weight, counter 0, no Record.
- Workout: client-generated ID (idempotency key), date, logged sets, and a per-exercise outcome (new Target, decision code, Failure counter, Record), so the coach can see decisions with reasons and a resubmit can return the saved result.
- A new scheme needs no migration.

### Workout endpoint and flow (section 3)

- Validate → on errors 400 with every error, nothing saved → run the engine per exercise → save workout, outcomes, exercise states and records in one transaction → return per exercise the new Target, code, Lithuanian reason, Failure counter and Record.
- Resubmitting a saved workout ID returns the saved result without running the engine.
- Concurrent submits on the same exercise state cannot both progress (concurrency token).
- Thin endpoints, no generic repository layer.

### API for the client (step 4 of section 7)

- Endpoints the next session's pages need: the client's current Targets and Records; workout submit with decisions and reasons; coach program creation, assignment, client decisions and stuck clients; owner invitations and plan usage; administrator gyms and plans. Exact endpoints: see Account and catalogue decisions.

### Development process (section 6)

- The section 3 scenarios become tests before engine code; the agent may not change them without the author's consent.
- Every change is a separate branch and pull request; code the author does not understand is not merged; tests run locally before merging (GitHub Actions later).
- Check authorization, the gym filter and that every suggested package exists and is maintained.

## Testing Decisions

- Good tests check external behaviour through a few seams, never private helpers:
  1. **`ProgressionEngine`** (unit): parameters (JSON), state and the logged workout in; errors or per-exercise outcomes out.
  2. **`Weight`** (unit): formats in lt-LT and en-US, case-insensitive formats, unknown format, parsing, equality, hashing, comparison, operators, negative results.
  3. **HTTP API** (integration, `WebApplicationFactory` + real PostgreSQL via Testcontainers): every endpoint, including a gym isolation test per endpoint.
- Engine scenarios first, approved before implementation: the five section 3 scenarios plus clarified-rule tests (12-rep cutoff, 1-rep rule, extra sets rejected, Hold 61 → 60, 498 + 5 → 500 Limit, record rounding to the nearest 0.1 kg).
- Section 7 demo scenario as an API test: the client has squat 3 × 5–8 (+5 kg) and bench 3 × 6–10 (+2,5 kg) and one earlier workout (squat 60 × 7, 6, 6 → Record 74,0; bench 47,5 × 7, 5, 4 → Failure, counter 1, Record 58,6). The client sees Targets 60 kg and 47,5 kg, logs squat 60 × 8, 8, 8 and bench 47,5 × 7, 5, 4: squat 65 kg Increase, Record 76,0; bench 42,5 kg Deload; the coach sees both decisions with reasons. A set with 1000 kg is rejected.
- Section 4 check: at least 3 tests for the second scheme; all earlier tests pass unchanged.
- Every homework feature has at least one test, named in the homework table.
- No prior art: the repository has no code yet.

## Out of Scope

- From section 2: payments, leaderboards, notifications and emails, offline use, mobile app, AI features.
- This session: the Angular client (skeleton, NSwag generation, pages). It is next session's work, built on this API.
- Lean path (`docs/roadmap.md`, 2026-11-29): Custom exercises, moving a client to another coach and editing a program after creation are deferred. Owner, administrator, invitation and program pages are deferred in the client; their endpoints stay in scope.

## Account and catalogue decisions

Settled in a grilling session (previously open questions).

1. **Invitations:** single-use links valid for 7 days, revocable while pending. The owner invites coaches; coaches invite clients, and a client's coach is the coach who invited them. The invitee sets name, email and password. The owner can move a client to another coach in the same Gym; state and Records stay. *Deferred (lean path, `docs/roadmap.md`): moving a client.*
   **Changed 2026-12-08 (author's decision, step 7; design document sections 1–2: the owner invites clients):** the owner invites clients too, choosing the client's coach. `POST /invitations` takes an optional `coachId`, only with role client (with role coach → 400). An owner without the coach role must give it; an owner who is also a coach may (without it, the coach is the owner); a coach who is not an owner may give only their own ID (any other → 403). The coach must be a coach of the caller's Gym, looked up through the gym filter: another Gym's user, a missing user and a non-coach get the same 400, never 404. The Invitation stores `CoachId`; accepting sets the client's coach from it, otherwise from the inviter, so Invitations created before the change still work. The Plan's client limit check is unchanged. Details: `docs/specs/2026-12-08-plates-step7.md`.
2. **Plan limits:** a new Gym starts on the 5-client plan. Active clients plus pending client invitations count toward the limit. If the administrator lowers a plan below the current count, existing clients stay and only new client invitations are refused.
3. **Self-employed coach:** one user may hold both owner and coach roles in one Gym: the administrator's owner invitation has an "also coach" option. A user belongs to exactly one Gym; the platform administrator belongs to none.
4. **Programs:** one active program per client; assigning a new one replaces the old. Changing an exercise's parameters after assignment keeps its state (Target, Failure counter, Record) and applies from the next workout. A Record carries over when a new program re-uses the exercise. *Deferred (lean path, `docs/roadmap.md`): editing a program after creation; the rule about changed parameters applies once it is added.*
   **Built in step 7 (2026-12-08):** `PUT /programs/{id}`; an added exercise gets its state from the edit, in the same transaction. Details: `docs/specs/2026-12-08-plates-step7.md`.
5. **Exercises:** a global catalogue of well-known Exercises, seeded by a migration in every environment and changed only by new migrations; not gym-owned. Coaches and owners can create Custom exercises (variations or new movements) that belong to their Gym (with `TenantId` and the gym filter) and never enter the catalogue. A variation has no link to its base Exercise and has its own Record. *Deferred (lean path, `docs/roadmap.md`): Custom exercises; the prototype uses the catalogue only.*
6. **Platform administrator:** has no Gym. Admin endpoints (list gyms, create a gym with its owner invitation, change the plan) are their own group for the admin role only. An integration test checks that other roles get 403.
   **Gym filter bypasses:** users carry `TenantId` and are gym-filtered like every other gym-owned entity. `IgnoreQueryFilters()` is called only in a small, named set of places, easy to audit: login, invitation lookup and acceptance (anonymous, so there is no gym yet), and the admin endpoints. Each has its own test. (Decided 2026-11-30, step 3 slicing.)
7. **Stuck and endpoints:** a client is Stuck on an exercise when its latest decision is Failure, Deload or Limit; the coach's client list shows each client's stuck-exercise count. Endpoints per role follow the user stories and are fixed when step 3–4 slices are written.
8. **Demo data:** seeded at API startup in Development only, when the database is empty: one Gym, an owner/coach, a client, the section 7 program and the earlier workout, run through the engine so its state is computed.
9. **Homework #19 today:** `SetEvaluation` alone covers bitwise operations; the `Permission` flags arrive with step 3.
