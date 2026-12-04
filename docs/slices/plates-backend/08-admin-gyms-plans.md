# 08: Admin: gyms and plans

**What to build:** the platform administrator manages Gyms through their own endpoint group. They list Gyms with their Plan and client count, create a Gym together with its owner Invitation link (optionally an owner who is also a coach, for a self-employed coach), and change a Gym's Plan by hand. Access is checked with a `[Flags] Permission` enum per role; every other role gets 403.

**Blocked by:** 07 (Database, login and gym context).

**Status:** done

**Branch:** before any change, create `admin-gyms-plans` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation:
  - `POST /admin/gyms` creates a Gym on the 5-client plan and returns its owner Invitation link; the Invitation belongs to the new Gym, has the owner role (plus coach when "also coach" is set), expires 7 days after creation (fixed `TimeProvider`) and is pending;
  - `GET /admin/gyms` lists every Gym with its Plan, client limit and client count (seeded clients across two Gyms are counted per Gym);
  - `PUT /admin/gyms/{id}/plan` changes the Plan; an unknown Gym → 404;
  - an empty Gym name → 400 with the Lithuanian error below;
  - owner, coach and client (of any Gym) get 403 on all three endpoints; anonymous gets 401;
  - `Permission` checks: a role's granted flags include a required flag, a missing flag is refused, and a combined requirement needs every flag (`(granted & required) == required`).
- [x] `[Flags] enum Permission` (e.g. manage gyms, invite coaches, invite clients, view plan usage; the exact set fixed in the slice), a role → permissions map, and one way to require a permission on an endpoint or endpoint group, checked with `(granted & required) == required`. Later slices and step 4 use the same mechanism.
- [x] `Invitation` entity, gym-owned (`TenantId`, picked up by the global filter from slice 07 without extra code): role(s), inviter (null for the administrator), created and expiry time (7 days, from `TimeProvider`), status (pending, accepted, revoked). The link carries a random, unguessable token; only a hash of the token is stored. Migration added.
- [x] Admin endpoints are one group under `/admin`, platform administrator only. They are a named `IgnoreQueryFilters()` place (counting clients across Gyms, writing the owner Invitation into the new Gym); each bypass is covered by the tests above.
- [x] Lithuanian errors (exact texts):
  - „Įveskite sporto salės pavadinimą“
- [x] The Invitation link format is fixed here (base URL from configuration + token), so the Angular page can be added later without an API change.
- [x] Homework row #19 completed: `Permission` with `|` and `&`, its tests named.
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Notes

- Gym names are not unique (no unique index); two Gyms may share a name. The name is trimmed and at most 200 characters.
- The Invitation link is `{Invitations:BaseUrl}/invite/{token}` (`appsettings.json`: `http://localhost:4200`). It points to the Angular accept page, which is deferred on the lean path (`docs/roadmap.md`); until then slice 09 accepts the Invitation through the API (`POST /invitations/{token}/accept`).
- `Permission`: `ManageGyms` (platform administrator), `InviteCoaches | ViewPlanUsage` (owner), `InviteClients` (coach), `None` (client); a user with several roles holds all their flags. `RequirePermission(...)` on an endpoint or group: no token → 401, a missing flag → 403.
- Plans travel as strings (`UpTo5Clients`, `UpTo30Clients`, `Unlimited`; `JsonStringEnumConverter` for every enum); `clientLimit` is 5, 30 or null.

## Deviations

- **Extra Lithuanian texts** (approved with the test list): „Sporto salės pavadinimas negali būti ilgesnis nei 200 simbolių“ (400, name over 200 characters after trimming), „Sporto salė nerasta“ (404, unknown Gym on `PUT /admin/gyms/{id}/plan`), „Pasirinkite planą“ (400, unknown or missing plan; only the exact names are accepted).
- **One `IgnoreQueryFilters()` call, not two.** The client count across Gyms needs the bypass. Writing the owner Invitation into the new Gym does not: inserts never pass through the query filter, so it only sets `TenantId` to the new Gym. The test checks that the Invitation is visible through the new Gym's filter and not through another Gym's.
- **`POST /admin/gyms` returns 201 without a `Location` header** (agreed after review): there is no single-Gym endpoint for it to point to.
- **`clientCount` counts client users only.** Pending client Invitations join the count in slice 11, which puts the count in one shared place.
- **Test fixture:** `PlatesApiFactory.Clock` (`TestClock`: real time until frozen, frozen at the current real time so JWTs stay valid) and `AddClientAsync`. Earlier tests unchanged.
