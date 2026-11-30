# 11: Coaches invite clients, with plan limits

**What to build:** a coach invites clients by link through the same Invitation endpoints; the client's coach is the coach who invited them. A client Invitation that would take the Gym past its Plan's client limit (5, 30 or unlimited) is refused. The owner sees their Gym's Plan and usage. If the administrator lowers the Plan below the current count, existing clients stay and only new client Invitations are refused.

**Count rule:** clients counted toward the limit = all client users of the Gym plus its pending client Invitations. "Active clients" means all client users of the Gym: nothing in scope deactivates a client. Expired and revoked Invitations do not count.

**Blocked by:** 10 (Owner invites coaches).

**Status:** todo

**Branch:** before any change, create `client-invitations-plan-limits` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation:
  - end to end: a coach invites a client, the client accepts and logs in, and `GET /me` shows that coach;
  - a coach (or owner who is also coach) can invite a client; an owner without the coach role → 403 for a client Invitation; a client cannot invite anyone;
  - the 5-client plan: with 3 client users and 2 pending client Invitations, the next client Invitation → 400 with the limit error; after revoking one, it succeeds; an expired Invitation does not count;
  - coach Invitations do not count toward the limit;
  - the unlimited plan never refuses;
  - the administrator lowers a Gym from 30 to 5 while it has 7 clients: all 7 still log in and `GET /me` works; the next client Invitation is refused; usage shows 7 of 5;
  - `GET /gym` (owner) returns the Gym name, Plan, client limit (null for unlimited), client users, pending client Invitations and the total; a coach or client → 403;
  - gym isolation: clients and pending Invitations of gym B never count toward gym A's limit or appear in gym A's `GET /gym`; filling gym B to its limit does not block gym A.
- [ ] The client-limit check and the count used by `GET /gym` and by the admin's gym list (slice 08) come from one place, so they cannot disagree.
- [ ] Two client Invitations created at the same moment cannot both pass the last free place (e.g. the check and insert in one transaction with a lock on the Gym row); covered by a test.
- [ ] No new `IgnoreQueryFilters()` call: the count runs inside the caller's Gym through the global filter.
- [ ] Lithuanian errors (exact texts; the limit is formatted from the Plan, not hard-coded):
  - „Pasiekta plano klientų riba (5). Norėdami pakviesti daugiau klientų, pakeiskite planą.“
- [ ] `dotnet build` and `dotnet test` pass; earlier tests unchanged.
