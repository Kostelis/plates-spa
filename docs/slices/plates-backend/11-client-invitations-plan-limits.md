# 11: Coaches invite clients, with plan limits

**What to build:** a coach invites clients by link through the same Invitation endpoints; the client's coach is the coach who invited them. A client Invitation that would take the Gym past its Plan's client limit (5, 30 or unlimited) is refused. The owner sees their Gym's Plan and usage. If the administrator lowers the Plan below the current count, existing clients stay and only new client Invitations are refused.

**Count rule:** clients counted toward the limit = all client users of the Gym plus its pending client Invitations. "Active clients" means all client users of the Gym: nothing in scope deactivates a client. Expired and revoked Invitations do not count.

**Blocked by:** 10 (Owner invites coaches).

**Status:** done

**Branch:** before any change, create `client-invitations-plan-limits` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation:
  - end to end: a coach invites a client, the client accepts and logs in, and `GET /me` shows that coach;
  - a coach (or owner who is also coach) can invite a client; an owner without the coach role → 403 for a client Invitation; a client cannot invite anyone;
  - the 5-client plan: with 3 client users and 2 pending client Invitations, the next client Invitation → 400 with the limit error; after revoking one, it succeeds; an expired Invitation does not count;
  - coach Invitations do not count toward the limit;
  - the unlimited plan never refuses;
  - the administrator lowers a Gym from 30 to 5 while it has 7 clients: all 7 still log in and `GET /me` works; the next client Invitation is refused; usage shows 7 of 5;
  - `GET /gym` (owner) returns the Gym name, Plan, client limit (null for unlimited), client users, pending client Invitations and the total; a coach or client → 403;
  - gym isolation: clients and pending Invitations of gym B never count toward gym A's limit or appear in gym A's `GET /gym`; filling gym B to its limit does not block gym A.
- [x] The client-limit check and the count used by `GET /gym` and by the admin's gym list (slice 08) come from one place, so they cannot disagree.
- [x] Two client Invitations created at the same moment cannot both pass the last free place (e.g. the check and insert in one transaction with a lock on the Gym row); covered by a test.
- [x] No new `IgnoreQueryFilters()` call: the count runs inside the caller's Gym through the global filter. (On the gym-scoped paths; the admin list needs one, see Deviations.)
- [x] Lithuanian errors (exact texts; the limit is formatted from the Plan, not hard-coded):
  - „Pasiekta plano klientų riba (5). Norėdami pakviesti daugiau klientų, pakeiskite planą.“
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Notes

- Wire contract (approved with the test list). All errors are ProblemDetails; the Gym comes only from the JWT.
  - `POST /invitations` with `{ "role": "client" }` → 201 `{ id, roles, expiresAt, link }`, the caller as inviter (the client's coach on accept). An owner without the coach role → 403 (step (b)); a client → 403 (the gate). Over the limit → 400 **plain problem** (not a field error: the role is valid, the Gym's state refuses it) with `detail` „Pasiekta plano klientų riba ({limit}). Norėdami pakviesti daugiau klientų, pakeiskite planą.“, formatted from `Plan.ClientLimit()` (`InviterEndpoints.ClientLimitReached`).
  - `GET /gym` (`ViewPlanUsage`, owner) → 200 `{ id, name, plan, clientLimit, clientUsers, pendingClientInvitations, clientCount }`; `clientLimit` null for unlimited, `clientCount` = the total the limit is checked against. Coach, client or administrator → 403; no token → 401.
  - `GET /admin/gyms` and `PUT /admin/gyms/{id}/plan`: shape unchanged; `clientCount` is now the total (client users + pending client Invitations), the same number as `GET /gym`.
- **One place for the count: `Gyms/ClientUsage.cs`.** `IQueryable<Gym>.WithClientUsage(db, users, invitations, now)` holds the count rule (client users: users with the client role; pending client Invitations: `Invitation.PendingAt(now)` with the client role) and returns `ClientUsage(ClientUsers, PendingClientInvitations)` with `Total`, in one SQL statement, counting per Gym by `TenantId`. The caller passes the sources: `GET /gym` and the limit check pass the gym-filtered `db.Users`/`db.Invitations`; the admin passes the bypassed sets. All three take `now` from `TimeProvider`.
- **`POST /invitations` order** (extends slice 10's): gate → (a) role not invitable → 400 → (b) flags do not cover the role → 403 → for the client role, lock + limit check → 400 → (c) insert → commit.
- **Concurrency.** `Create` opens a Read Committed transaction (`await using`, so the over-limit return and exceptions roll back). For a client Invitation, `SELECT * FROM "Gyms" WHERE "Id" = @tenantId FOR UPDATE` (`FromSql` + `ToListAsync`, uncomposed so EF Core sends it as written) locks the Gym row until commit or rollback; the Plan is read from the locked row, so a concurrent `PUT /admin/gyms/{id}/plan` waits too. Then one count statement, then rollback → 400 or insert → commit. A second request waits on the lock and its count sees the first's committed insert. `Create_Client_Concurrently_OnlyOneTakesTheLastPlace` (8 parallel requests, one place left: one 201, seven 400s, no 500) passed 5 of 5 runs with the lock and failed 10 of 10 runs with `FOR UPDATE` removed (all 8 got 201).
- **Accept is never refused by the limit.** A pending client Invitation is already counted, and accepting it turns pending into a user, so the total does not change; after a Plan downgrade only new client Invitations are refused (`Accept_PendingClientInvitation_AfterPlanLoweredBelowCount_Succeeds`). Accept is unchanged.
- **`GET` and `DELETE /invitations` stay owner-only** (`InviteCoaches`), so slice 10's approved 403 tests for coaches stand. The owner sees and can revoke every pending Invitation, including coaches' client Invitations, so a place can always be freed. A coach's own list and revoke is deferred.

## Deviations

- **Admin bypass on Invitations** (approved): the admin's gym list now counts pending client Invitations too, so `AdminEndpoints` passes `db.Invitations.IgnoreQueryFilters()` next to the existing Users bypass (the administrator has no Gym; counted per Gym by `TenantId`), covered by `ListGyms_ClientCountIncludesPendingClientInvitations_AndEqualsGetGym`. The "no new `IgnoreQueryFilters()`" criterion holds for the gym-scoped paths (`GET /gym`, the limit check). Source bypass count: 8 → 9.
- **Transaction for every role:** `Create` opens the transaction for coach Invitations too; only the client role takes the lock and counts, so for a coach it holds just the insert. One code path instead of a conditional transaction.
- **Tests that passed on first run** (the behaviour came with an earlier cycle): tests 2–5 (who may invite a client) came with the `InvitableRoles` entry; the limit-rule tests (revoke frees a place, expired/revoked/accepted and coach Invitations do not count, coach Invitation at the limit, unlimited, the 30-client text, accept after downgrade, gym B full) came with test 6's count, and were checked by dropping the pending/client conditions from the count (5 of them failed); `GET /gym`'s 403/401/unlimited/isolation tests came with the endpoint; the 30 → 5 end-to-end test came with all of these.
- **Earlier tests unchanged.** Only additions: `InvitableRolesTests.InvitingAClientNeedsInviteClients`, `AdminGymTests.ListGyms_ClientCountIncludesPendingClientInvitations_AndEqualsGetGym` (+ a private record); new files `ClientInvitationTests.cs`, `GymUsageTests.cs`.
