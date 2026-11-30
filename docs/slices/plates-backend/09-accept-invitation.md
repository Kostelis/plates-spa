# 09: Accept an invitation

**What to build:** a person opens an Invitation link without an account, sees which Gym and role it is for, and accepts it by entering their name, email and password. They become a user of that Gym in that role and are signed in (the response carries a JWT). The Gym comes only from the Invitation, never from the request. A client's coach is the person who invited them. After this slice the admin → owner path works end to end: the administrator creates a Gym, the owner accepts and logs in.

**Blocked by:** 08 (Admin: gyms and plans).

**Status:** todo

**Branch:** before any change, create `invitation-accept` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation:
  - end to end: the administrator creates a Gym, the owner accepts the Invitation, logs in, and `GET /me` shows the owner role and that Gym; with "also coach" the owner has both roles;
  - `GET /invitations/{token}` (anonymous) returns the Gym name, the role(s) and the expiry; an unknown token → 404;
  - accepting a client Invitation sets the client's coach to the inviter; `GET /me` for the client shows the coach (ID and name). The Invitation is seeded through the test helpers until slice 10 adds the endpoint;
  - an expired, already accepted or revoked Invitation is refused with its error and creates no user;
  - an email already used in any Gym is refused;
  - a password that is too short, an empty name and an invalid email are refused, all errors returned together;
  - gym isolation: the request body has no Gym field; extra fields (e.g. a `tenantId`) are ignored, and the new user always lands in the Invitation's Gym;
  - two accepts of the same token: only the first creates a user.
- [ ] `GET /invitations/{token}` and `POST /invitations/{token}/accept` (anonymous). Lookup and acceptance are named `IgnoreQueryFilters()` places (no Gym yet); each has its test above.
- [ ] Accepting creates the user with the Invitation's `TenantId` and role(s), sets `CoachId` to the inviter for a client, marks the Invitation accepted, all in one transaction, and returns the same token response as login.
- [ ] Password rules kept simple (minimum 8 characters) so every rule has a Lithuanian text; Identity's English errors never reach the response.
- [ ] Lithuanian errors (exact texts):
  - „Kvietimas nerastas“ (404)
  - „Kvietimo galiojimas baigėsi“
  - „Kvietimas jau panaudotas“
  - „Kvietimas atšauktas“
  - „Šis el. paštas jau naudojamas“
  - „Neteisingas el. pašto adresas“
  - „Įveskite vardą“
  - „Slaptažodis turi būti bent 8 simbolių“
- [ ] `dotnet build` and `dotnet test` pass; earlier tests unchanged.
