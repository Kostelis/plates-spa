# Plates: step 7 spec (closing the gaps to the design document)

Source of truth: the design document (`Plates_projektavimo_dokumentas.md`), sections 1, 2 and 5. This spec covers step 7 of `docs/roadmap.md`: the items the lean path deferred on 2026-11-29 that the design document names, built on the merged backend (`docs/specs/2026-10-26-plates-backend.md`) and client (`docs/specs/2026-12-06-plates-client.md`). It changes one backend rule, account decision 1 (owner invitations for clients, author's decision 2026-12-08), and adds program editing (account decision 4). Vocabulary: `GLOSSARY.md`. Decisions not in the design document are listed under Implementation Decisions and in the roadmap's decision log; the spec and the decisions marked *approved* were approved by the author on 2026-12-08.

## Problem Statement

The prototype shows the section 7 scenario, but only on seeded data. Everything before the first workout still happens through the OpenAPI document or not at all: a platform administrator cannot create a Gym or change its Plan in the browser, an owner cannot invite anyone or see the Plan's usage, an invitee cannot accept a link (the link points to `/invite/{token}`, a page that does not exist), and a coach cannot create a program or assign it. Section 1 says the owner invites coaches **and clients**, but the backend lets only coaches invite clients, so an owner without the coach role cannot. The backend spec promises that a coach can change an exercise's parameters after assignment and that the state is kept (account decision 4), but there is no endpoint to edit a program. Finally, the OpenAPI document does not describe the `errors` list of a 400 or the login 401, so the client declares that error shape by hand.

## Solution

Close those gaps on the existing stack, with no new package:

- **Backend:** document the 400 `errors` list and the login 401 in OpenAPI; let an owner invite a client for a chosen coach of the Gym (`coachId` on `POST /invitations`, stored on the Invitation, one migration) with a new `GET /coaches` list for the owner's dropdown; add `PUT /programs/{id}` that keeps every client's state for kept exercises and creates a fresh state, in the same transaction, for an added exercise for every client whose active program it is.
- **Client:** role navigation in the header with a start page for every role (the "no pages yet" page goes away); a public accept-invitation page; the administrator's Gym list with Gym creation and Plan change; the owner's Gym page (Plan usage, pending Invitations, invite a coach or a client); the coach's client invitation; program list, creation and editing (Catalogue exercises, double progression); assigning a program to a client.
- The README walkthrough grows from the section 7 scenario to the full journey: administrator → owner → coach → client.

## User Stories

### Platform administrator

1. As a platform administrator, I want to land on a list of every Gym with its Plan and client count after signing in, so that I see the platform at a glance.
2. As a platform administrator, I want to create a Gym by name, optionally with the owner also being a coach (a self-employed coach), so that a new Gym can start.
3. As a platform administrator, I want the owner's invitation link shown right after creating the Gym, with a copy button, so that I can send it to the owner (no emails in the prototype).
4. As a platform administrator, I want to change a Gym's Plan (5, 30 or unlimited clients) by hand, so that plans work without payments.
5. As a platform administrator, I want the server's Lithuanian messages shown at the field they belong to („Įveskite sporto salės pavadinimą“), so that I fix the input at once.

### Accepting an invitation

6. As an invitee, I want the link to open a page that names the Gym and my role(s), so that I know what I am joining.
7. As an invitee, I want to enter my name, email and password and join with one button, so that onboarding needs no manual account.
8. As an invitee, I want to be signed in and sent to my start page after joining, so that I can start at once.
9. As an invitee, I want each field's error shown under it („Šis el. paštas jau naudojamas“, „Slaptažodis turi būti bent … simbolių“), so that I fix everything in one go.
10. As an invitee with an expired, revoked, used or unknown link, I want the server's message („Kvietimo galiojimas baigėsi“, „Kvietimas atšauktas“, „Kvietimas jau panaudotas“, „Kvietimas nerastas“) and no form, so that I know to ask for a new link.

### Gym owner

11. As an owner without the coach role, I want to land on my Gym's page after signing in, so that I see my Plan and invitations first.
12. As an owner, I want my Plan, its client limit and the client count (clients plus pending client invitations) shown, so that I know how many places are left.
13. As an owner, I want to invite a coach and get a link to send, so that coaches join without manual accounts.
14. As an owner, I want to invite a client for a coach of my Gym that I choose, so that I can onboard clients even when I do not coach (design document section 1).
15. As an owner who is also a coach, I want the coach preselected as myself when inviting a client, so that the self-employed case stays one click.
16. As an owner, I want an invitation beyond my Plan's client limit refused with the server's message, so that the Plan is respected.
17. As an owner, I want the pending invitations listed with role, inviter, the client's coach, and expiry, and a button to revoke each, so that I can withdraw a link sent by mistake.

### Coach

18. As a coach, I want to invite a client from my client list and get a link to send, so that my client joins with me as their coach.
19. As a coach, I want a list of my programs, so that I see what I can assign.
20. As a coach, I want to create a program: a name and Catalogue exercises, each with sets, rep range, starting weight, Increment, Deload percentage (default 10 %) and Failure limit (default 2), so that the rules fit each client.
21. As a coach, I want every server error shown at the exercise it belongs to (e.g. an Increment that is not a multiple of 2,5 kg) and the program-level ones above the form, so that I fix them in one go.
22. As a coach, I want to edit a program: rename it, change parameters, add, remove and reorder exercises, so that the program follows the client's progress.
23. As a coach, I want a parameter change to keep every client's Target, Failure counter and Record and to apply from the next workout (account decision 4), so that editing never resets progress.
24. As a coach, I want an exercise I add to start at its starting weight for every client on the program, with an existing Record kept, so that the client can log it in the next workout.
25. As a coach, I want an exercise I remove to keep each client's state, so that adding it back later or using it in another program keeps the Record.
26. As a coach, I want to assign one of my programs to one of my clients, seeing their current program, so that the client gets a program without the OpenAPI document.
27. As a coach, before assigning, I want to be told that every exercise of the program starts again from its starting weight and only the Records stay, so that I do not reset a client by accident.

### Everyone signed in

28. As a signed-in user, I want header links to every page my roles allow (client: Treniruotė; coach: Klientai, Programos; owner: Sporto salė; administrator: Sporto salės), so that an owner who is also a coach can reach both sides.
29. As a signed-in user, I want a page of a role I do not have to send me to my start page, so that I never see a broken page (as in step 6).

### Developing and presenting

30. As a developer, I want the OpenAPI document to describe the 400 `errors` list and the login 401, so that NSwag generates the error types and the client stops declaring them by hand.
31. As a presenter, I want the README to walk the whole journey in the browser (administrator creates a Gym, owner accepts and invites a coach and a client, coach creates and assigns a program, client logs a workout), so that I can show the design document's scope end to end.

## Implementation Decisions

### OpenAPI cleanup (slice 01)

- One documentation type for a 400 with a list: `RequestErrorsProblemDetails` (`ProblemDetails` plus `errors: ErrorItem[]`), where an item is `{ message, exerciseIndex?, exerciseId?, setNumber? }`: the union of the two shapes the API already sends (the request error and the engine's rule 1 `ValidationError`). The JSON on the wire does not change; only the document does. *Approved 2026-12-08:* one item type for both shapes, because the client already treats them as one (`ApiErrorItem`), and two schemas would only move the union into the client.
- Declared with `.Produces<RequestErrorsProblemDetails>(400, "application/problem+json")` on `POST /workouts`, `POST /programs` and (slice 03) `PUT /programs/{id}`. A 400 with only `detail` (request shape, no active program) fits the same schema with `errors` absent.
- `POST /auth/login` documents its 401 as `ProblemDetails` (`.ProducesProblem(401)`).
- The client snapshot and the generated file are regenerated (`npm run generate:api`) and committed together; the hand-written `ApiErrorItem` is replaced by the generated type. No page behaviour changes.
- Left as they are (seen, not in scope): the other undocumented problem statuses (404/409/410 of the invitation endpoints, 404 of assignment and Plan change, 403s) and operation IDs. The generated client throws `ApiException` with the status for any of them, and `toPageError` already reads `detail` from the body, so the pages do not depend on them.

### Owner invitations for clients (slice 02; author's decision 2026-12-08, changes account decision 1)

- `POST /invitations` takes an optional `coachId`, allowed only with `role = client`. Rules, checked in this order after today's role check:
  1. A role that cannot be invited → 400 (unchanged). A caller whose roles do not cover the role → 403 (unchanged; the owner role now also grants `InviteClients`, see below).
  2. `coachId` with `role = coach` → 400 „Trenerį galima nurodyti tik kviečiant klientą“ (key `coachId`). *Approved text.*
  3. A coach who is not an owner: `coachId` must be absent or the caller's own ID; any other ID → 403. A coach does not assign clients to other coaches.
  4. An owner without the coach role: `coachId` is required → 400 „Pasirinkite trenerį“ (key `coachId`). *Approved text.*
  5. An owner who is also a coach: `coachId` is optional; without it the coach is the caller (today's behaviour).
  6. `coachId` must be a user with the coach role in the caller's Gym, looked up **through the gym query filter** (no `IgnoreQueryFilters()`). Another Gym's user, a missing user and a non-coach all get the same 400 „Treneris nerastas“ (key `coachId`), never 404, so other Gyms stay hidden. *Approved text.*
  7. The Plan's client limit check, unchanged (row lock, count, 400).
- **Permissions:** the owner role gains `InviteClients` in `RolePermissions` (one flag added to one line). Without it an owner without the coach role would get 403 before rule 4.
- **Data:** `Invitation.CoachId` (nullable `Guid`, FK to users, `Restrict`), one migration. Stored for every client Invitation: the chosen coach, or the caller when the caller is the coach. Accept sets the new client's `CoachId` from `Invitation.CoachId`, otherwise from `InvitedById`, so pending Invitations created before the migration still work.
- **List:** `GET /invitations` (owner) adds `coach` (`{ id, displayName }`, the same shape as `invitedBy`): `CoachId`, falling back to `InvitedById` for a client Invitation; null for a coach Invitation.
- **Coach list for the dropdown:** no endpoint lists the Gym's coaches today (`GET /clients` lists the caller's own clients). A new `GET /coaches` (tag `Gym`), owner only through the existing `InviteCoaches` flag (the same gate as the Invitation list), returns the Gym's users with the coach role (`{ id, displayName }`), ordered by name in Lithuanian order, through the gym filter. *Approved 2026-12-08:* reusing `InviteCoaches` instead of a new `Permission` flag, since the only use is the owner's invitation form.
- **Approved test that changes (author's consent given 2026-12-08):** `ClientInvitationTests.Create_ClientRole_ByOwnerWithoutCoachRole_Returns403` becomes a 400 „Pasirinkite trenerį“ under rule 4. No other approved test is expected to change; the slice stops and asks if one does.
- **Tests:** each rule above; the gym isolation test for `coachId` (a coach of another Gym → 400, nothing stored) and for `GET /coaches` (only the caller's Gym); accepting stores the chosen coach as the client's `CoachId`; an Invitation without `CoachId` (inserted directly, as before the migration) still gives the inviter as coach; the list shows the coach; the limit check still applies to owner client Invitations.
- Moving an existing client to another coach stays out of scope.

### Program editing (slice 03; account decision 4)

- `PUT /programs/{id}` (tag `Programs`, `ManagePrograms`), the same body as `POST /programs` and the same checks (`CheckProgram`, `CheckExercise`, scheme parameter check in the engine), every error at once. Answers 200 with the `ProgramResponse`.
- Only the creator coach edits (decision C, 2026-12-05). Another coach's program, another Gym's program and a missing one get the same 404 „Programa nerasta“. The program is looked up first, then the body is checked.
- Exercises are matched by Catalogue `ExerciseId`:
  - **Kept** (in both, same scheme key): the new parameters are stored; no client's state changes. Changes apply from the next workout, since the workout endpoint reads the parameters at submit time. A changed starting weight affects only clients who later get the exercise fresh.
  - **Removed:** the program exercise row goes; every client's state for it stays (as on reassignment), so the Record carries over if the exercise comes back.
  - **Added:** for every client whose `ActiveProgramId` is this program, a state as on assignment: `engine.Start` gives Target = starting weight and a fresh scheme state. If the client already has a state row for the exercise (from an earlier program), it is reset the same way and its Record kept, exactly as assignment does. *Approved 2026-12-08:* the same rule as assignment, so a Record always carries over and "fresh" never deletes a Record.
  - **Scheme key changed** on a kept exercise: treated as removed and added (state reset, Record kept), since the old scheme state JSON does not fit the new scheme. Not testable on `main`, which has one scheme; noted in the slice.
  - Order and name may change freely.
- One `SaveChanges`, one transaction: the program, its exercises and every new or reset state together or not at all. The program's exercise rows are deleted and inserted again (nothing references them: workouts reference the Catalogue exercise), which avoids the unique (program, position) index tripping during a reorder.
- **Races** (author's decision 2026-12-08): the save catches, as `AssignmentEndpoints` does, `DbUpdateConcurrencyException` (a second edit's DELETE of the exercise rows affects 0 rows, or a state's `xmin` token changed) and a unique violation on the program-exercise indexes `IX_ProgramExercises_ProgramId_Position` and `IX_ProgramExercises_ProgramId_ExerciseId` or on the state index `IX_ExerciseStates_ClientId_ExerciseId`, each matched by constraint name. Any of them → 409 „Programa ką tik pakeista. Bandykite dar kartą.“, nothing saved. This covers two edits of the same program at once (without it the second is a 500) and an edit racing an assignment or workout that writes the same state first. A workout reads the program's exercises before the states, so it sees either the whole edit or none of it. *Author's decision 2026-12-09 (slice 03 review):* an assignment of the program during an edit writes no row the edit writes, so without more it could start the old exercise list after the edit had read the clients, leaving the client without a state for an added exercise (`GET /me/targets` and `POST /workouts` then 500). Both endpoints therefore lock the program row as the first statement of an explicit transaction that the save runs in: the assignment takes `FOR UPDATE` and reads the exercises only after it; the edit takes `FOR KEY SHARE` before it reads the clients on the program. `FOR KEY SHARE` blocks the assignment's `FOR UPDATE` but not another edit, so two edits still both reach the DELETE and the second gets 409. No migration. Slice 03 proves the two-edit race and the edit-and-assignment race with parallel tests using the test-only `CommandGate`.
- **Known limitation (no migration):** an added exercise reset from an older state keeps its latest saved outcome, so if that outcome was Failure, Deload or Limit it counts as Stuck until its next workout; the same as slice 16's reassignment note (fixing it needs an assignment timestamp).
- This closes the roadmap's open alternative (endpoints tolerating a missing state row): states are created by the edit, as the author asked.
- **Tests:** two simultaneous edits of the same program → one 200, one 409, and the program equals the winner's body; a parameter change keeps Target, Failure counter and Record; the next workout uses the new parameters; an added exercise appears in `GET /me/targets` at its starting weight for every client on the program, and `POST /workouts` accepts it; an added exercise with an older state keeps its Record; a client on another program gets no state; a removed exercise keeps its state and disappears from Targets; validation errors as for creation; another coach → 404; **gym isolation:** another Gym's coach → 404 and nothing changes in either Gym; the client role and an owner without the coach role → 403.
- No new endpoint to read one program: the edit page takes the program from `GET /programs` (the list includes the exercises and parameters), as the decisions page takes the name from `GET /clients`.

### Client: navigation and start pages (slice 04)

- **Start page by role,** first match: coach → `/clients`; client → `/workout`; owner → `/gym`; platform administrator → `/admin/gyms`. The `/welcome` page and its guard are removed; every role now has pages. **Approved client tests that change (author's consent given 2026-12-08):** `login.spec.ts` (an owner lands on `/welcome`) and `session.spec.ts` (the `/welcome` cases and "an owner without the coach role" → `/welcome`).
- **Header links** by role, in this order: Treniruotė (client), Klientai and Programos (coach), Sporto salė (owner), Sporto salės (administrator). The current page's link is marked. Route guards check the role as today (`roleGuard`); the API still checks every permission.
- `toPageError` also reads the dictionary form of `errors` (ASP.NET's `HttpValidationProblemDetails`, `{ field: [messages] }`), which the accept, admin and invitation endpoints send, as field errors keyed by field name.

### Client: pages

Routes (English paths, Lithuanian texts):

| Route | Who | Page |
|---|---|---|
| `/invite/:token` | anyone, signed in or not | accept an Invitation |
| `/admin/gyms` | administrator | Gyms, create, change Plan |
| `/gym` | owner | Plan usage, Invitations |
| `/clients` | coach | (existing) plus „Pakviesti klientą“ |
| `/clients/:clientId/program` | coach | assign a program |
| `/programs` | coach | own programs |
| `/programs/new`, `/programs/:programId` | coach | create, edit |

- **Accept (`/invite/:token`):** `GET /invitations/{token}` first; 404/409/410 show the API's `detail` and no form. Otherwise „Kvietimas į {Gym}“ with the role(s) in Lithuanian (klientas, treneris, savininkas) and the expiry, then name, email, password (empty fields caught in the client with the login page's texts plus „Įveskite vardą“) and „Prisijungti prie sporto salės“. The 200 `LoginResponse` is stored exactly as a login (the token, then `GET /me`), replacing any session in the tab, then the start page. A 400's field errors show under their fields. The page is public: the interceptor adds no token when there is no session, and the page works when one exists.
- **Administrator (`/admin/gyms`):** a table of name, Plan, „{count} iš {limit}“ clients („{count}, neribota“ for unlimited) and a Plan select per row that calls `PUT /admin/gyms/{id}/plan` on change and updates the row from the response. A form „Nauja sporto salė“ (name, checkbox „Savininkas taip pat treneris“) → `POST /admin/gyms` → the new row and a box with the owner's link and „Kopijuoti“ (`navigator.clipboard`, the link also selectable as text).
- **Owner (`/gym`):** `GET /gym` → Gym name, Plan, client limit, „Klientai: {users}, laukiantys kvietimai: {pending}, iš viso {count} iš {limit}“. Buttons „Pakviesti trenerį“ and „Pakviesti klientą“; the client invitation has a coach select from `GET /coaches` (the caller preselected when they are a coach; otherwise no preselection and the server's „Pasirinkite trenerį“ applies). Each success shows the link with „Kopijuoti“, then reloads usage and the list. The pending list from `GET /invitations`: role, „Pakvietė“ (inviter or „Administratorius“ when null), coach (client Invitations), „Galioja iki“, „Atšaukti“ (`DELETE /invitations/{id}`, then reload; 400/404 show the `detail`). The limit 400 shows its `detail` above the buttons.
- **Coach's invitation:** on `/clients`, „Pakviesti klientą“ → `POST /invitations` `{ role: "client" }` → the link box. The coach has no list of pending Invitations (the list endpoint is the owner's); not changed.
- **Programs (`/programs`):** `GET /programs`, newest first: name, exercise count, created date, a link to edit; „Nauja programa“; empty: „Programų dar nėra“.
- **Program form (`/programs/new` and `/programs/:programId`):** name; exercise rows, each: a Catalogue select (`GET /exercises`), sets, min and max reps, starting weight (comma or dot, as the workout form), Increment, Deload percentage as a percent (default 10) and Failure limit (default 2); add a row, remove a row, move a row up or down. Scheme key is always `double-progression` (the only scheme on `main`). The Deload percentage is sent as a fraction (`10` → `0.1`), the only conversion the client does; it parses the typed text, never computes on a weight. Client-side checks only for fields that are empty or not numbers (as the workout form); every rule stays on the server. Errors: `exerciseIndex` → under that row, no index → above the form. Create → `POST /programs`, edit → `PUT /programs/{id}`; success returns to `/programs`. The edit page loads the program from `GET /programs` (a missing one shows „Programa nerasta“) and shows a note: „Pakeitimai galioja nuo kitos treniruotės; klientų tikslai ir rekordai išlieka. Naujas pratimas prasidės nuo pradinio svorio.“
- **Assignment (`/clients/:clientId/program`):** reached from a „Keisti programą“ link in each client list row. Loads `GET /clients` (the name and current program) and `GET /programs`. Shows the current program or „Programa nepriskirta“, a radio list of the coach's programs, the warning „Priskyrus programą, visų jos pratimų tikslai prasidės nuo pradinio svorio, nesėkmių skaitikliai – nuo 0; rekordai išlieka.“ and „Priskirti“ → `PUT /clients/{id}/program` → back to `/clients`. 404 and 409 show the API's `detail`. No programs: „Programų dar nėra“ with a link to „Nauja programa“.
- Every new UI text above (other than the four approved backend texts) is proposed and listed again in its slice for the author's approval, as in step 6.

### Packages

- None. No NuGet or npm package is added. Each slice checks this again (`CLAUDE.md` rule). The migration uses the existing `dotnet-ef` tool.

## Testing Decisions

- **Backend:** as in steps 3–4: `WebApplicationFactory` + PostgreSQL via Testcontainers, one behaviour per test, Lithuanian texts asserted exactly, a gym isolation test for every new or changed endpoint (`POST /invitations` with `coachId`, `GET /coaches`, `PUT /programs/{id}`), and OpenAPI tests for the documented 400 schema and login 401. Tests first, shown to the author before the implementation.
- **Client:** as in step 6: the one seam (real router, real generated clients, `HttpTestingController`, DOM in and requests and text out), Vitest through the CLI, tests first and approved. Fixtures continue the section 7 names (Gym „Plates demonstracinis klubas“, coach Rūta Trenerė, client Mantas Klientas, program „Jėga A“).
- **Approved tests** are never changed or deleted without the author's consent. Consent given 2026-12-08 for exactly these: one backend test (slice 02) and `login.spec.ts` and `session.spec.ts` (slice 04), listed above; any other approved test that needs to change stops the slice for the author's consent.
- Before a slice is done: `dotnet build`, `dotnet test`, and for client slices `npm test` and `npm run build` in `client/`.
- **Manual:** the README's full journey on `docker compose up --build` (slice 11). The platform administrator comes from the existing bootstrap (`PlatformAdminBootstrap`, credentials from user secrets or `.env`).

## Out of Scope

- Custom exercises (account decision 5): the Catalogue only.
- Moving a client to another coach (account decision 1).
- Editing or deleting a program's Catalogue; deleting a program; a coach's own list of pending Invitations; revoking by a coach.
- Forms for the second scheme (`top-set-back-off`, never merged).
- Other OpenAPI polish: problem statuses other than the 400 list and login 401, operation IDs.
- A concurrency token on the program row: two simultaneous edits are caught by the save (409, see Races), not by a program token; an edit made after another one has committed overwrites it, as any later save does.
- From section 2: payments, leaderboards, notifications and emails (links are copied by hand), offline use, mobile app, AI features.
- **Optional, listed only, not planned:** CI (GitHub Actions running `dotnet test` and `npm test`; Testcontainers needs Docker on the runner; section 6 names it as future work); HTTPS/TLS in nginx (section 5's diagram says HTTPS; the prototype runs on `http://localhost`, which is enough for `crypto.randomUUID()` and `navigator.clipboard`).

## Further Notes

- `Invitations:BaseUrl` already points at the client (`http://localhost:4200`), and links are `{BaseUrl}/invite/{token}`, so the accept page's route matches the links the API has issued since slice 09; the `InvitationSettings` comment about the deferred page is updated in slice 05.
- The seeded demo data is unchanged; the full journey in the README starts from the administrator on top of it (a second Gym), so the section 7 demo still works from a fresh volume.
- Slices: `docs/slices/plates-step7/` (numbered from 01).
