# 09: Accept an invitation

**What to build:** a person opens an Invitation link without an account, sees which Gym and role it is for, and accepts it by entering their name, email and password. They become a user of that Gym in that role and are signed in (the response carries a JWT). The Gym comes only from the Invitation, never from the request. A client's coach is the person who invited them. After this slice the admin → owner path works end to end: the administrator creates a Gym, the owner accepts and logs in.

**Blocked by:** 08 (Admin: gyms and plans).

**Status:** done

**Branch:** before any change, create `invitation-accept` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation:
  - end to end: the administrator creates a Gym, the owner accepts the Invitation, logs in, and `GET /me` shows the owner role and that Gym; with "also coach" the owner has both roles;
  - `GET /invitations/{token}` (anonymous) returns the Gym name, the role(s) and the expiry; an unknown token → 404;
  - accepting a client Invitation sets the client's coach to the inviter; `GET /me` for the client shows the coach (ID and name). The Invitation is seeded through the test helpers until slice 10 adds the endpoint;
  - an expired, already accepted or revoked Invitation is refused with its error and creates no user;
  - an email already used in any Gym is refused;
  - a password that is too short, an empty name and an invalid email are refused, all errors returned together;
  - gym isolation: the request body has no Gym field; extra fields (e.g. a `tenantId`) are ignored, and the new user always lands in the Invitation's Gym;
  - two accepts of the same token: only the first creates a user.
- [x] `GET /invitations/{token}` and `POST /invitations/{token}/accept` (anonymous). Lookup and acceptance are named `IgnoreQueryFilters()` places (no Gym yet); each has its test above.
- [x] Accepting creates the user with the Invitation's `TenantId` and role(s), sets `CoachId` to the inviter for a client, marks the Invitation accepted, all in one transaction, and returns the same token response as login.
- [x] Password rules kept simple (minimum 8 characters) so every rule has a Lithuanian text; Identity's English errors never reach the response.
- [x] Lithuanian errors (exact texts):
  - „Kvietimas nerastas“ (404)
  - „Kvietimo galiojimas baigėsi“
  - „Kvietimas jau panaudotas“
  - „Kvietimas atšauktas“
  - „Šis el. paštas jau naudojamas“
  - „Neteisingas el. pašto adresas“
  - „Įveskite vardą“
  - „Slaptažodis turi būti bent 8 simbolių“
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Notes

- Wire contract (approved with the test list): `GET /invitations/{token}` → `{ gymName, roles, expiresAt }`; `POST /invitations/{token}/accept` with `{ name, email, password }` → 200 with the login response `{ token, expiresAt }`. Unknown or malformed token → 404; accepted → 409; expired (now ≥ `ExpiresAt`) or revoked → 410, on both endpoints. Field errors → 400 validation problem with keys `name`, `email`, `password`, all at once. Order on accept: 404 → Invitation state → field checks (including the email-in-use check) → transaction.
- Single use at the database level: inside the transaction a conditional `UPDATE … SET Status = 'Accepted' WHERE Id = … AND Status = 'Pending' AND ExpiresAt > now` must affect exactly one row; a concurrent accept waits on the row lock, then updates nothing and gets 409. Same email through two Invitations: Identity's unique `UserNameIndex` (the user name is the email; `RequireUniqueEmail` stays off) decides; its violation is rolled back and returned as „Šis el. paštas jau naudojamas“, any other unique violation is rethrown.
- Identity: `Password.RequiredLength = 8` and its other password rules off; `AllowedUserNameCharacters = ""` so any valid address is accepted. The existing test passwords (15 and 16 characters) are unaffected.
- Named `IgnoreQueryFilters()` places: lookup, and accept (the Invitation read and update, and the email-in-use check across all Gyms). `GET /me` reads the coach through the gym filter (same Gym).
- `GET /me` now has `coach`: `{ id, displayName }` for a client, null otherwise.

## Deviations

- **Extra Lithuanian text** (approved with the test list): „Vardas negali būti ilgesnis nei 200 simbolių“ (400, name over 200 characters after trimming, the `DisplayName` column length).
- **One test beyond the approved list:** five Invitations accepted in parallel with the same email: one succeeds, the others get „Šis el. paštas jau naudojamas“ and stay pending. It is the only test that reaches the unique-index branch.
- **`User.MaxDisplayNameLength` and `User.MinPasswordLength`** constants: shared by the model, the Identity options and the endpoint, so the limits cannot drift apart. No model change (no migration).
- **Login trims the email, matching accept** (after review): an email padded with spaces logs in. New test in `AccountTests`; existing tests unchanged.
- **Test fixture:** `PlatesApiFactory.SeedInvitationAsync` (through the real `InvitationIssuer`, with an optional adjustment for expired, accepted or revoked). Earlier tests unchanged.
