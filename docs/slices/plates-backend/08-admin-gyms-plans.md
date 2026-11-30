# 08: Admin: gyms and plans

**What to build:** the platform administrator manages Gyms through their own endpoint group. They list Gyms with their Plan and client count, create a Gym together with its owner Invitation link (optionally an owner who is also a coach, for a self-employed coach), and change a Gym's Plan by hand. Access is checked with a `[Flags] Permission` enum per role; every other role gets 403.

**Blocked by:** 07 (Database, login and gym context).

**Status:** todo

**Branch:** before any change, create `admin-gyms-plans` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation:
  - `POST /admin/gyms` creates a Gym on the 5-client plan and returns its owner Invitation link; the Invitation belongs to the new Gym, has the owner role (plus coach when "also coach" is set), expires 7 days after creation (fixed `TimeProvider`) and is pending;
  - `GET /admin/gyms` lists every Gym with its Plan, client limit and client count (seeded clients across two Gyms are counted per Gym);
  - `PUT /admin/gyms/{id}/plan` changes the Plan; an unknown Gym → 404;
  - an empty Gym name → 400 with the Lithuanian error below;
  - owner, coach and client (of any Gym) get 403 on all three endpoints; anonymous gets 401;
  - `Permission` checks: a role's granted flags include a required flag, a missing flag is refused, and a combined requirement needs every flag (`(granted & required) == required`).
- [ ] `[Flags] enum Permission` (e.g. manage gyms, invite coaches, invite clients, view plan usage; the exact set fixed in the slice), a role → permissions map, and one way to require a permission on an endpoint or endpoint group, checked with `(granted & required) == required`. Later slices and step 4 use the same mechanism.
- [ ] `Invitation` entity, gym-owned (`TenantId`, picked up by the global filter from slice 07 without extra code): role(s), inviter (null for the administrator), created and expiry time (7 days, from `TimeProvider`), status (pending, accepted, revoked). The link carries a random, unguessable token; only a hash of the token is stored. Migration added.
- [ ] Admin endpoints are one group under `/admin`, platform administrator only. They are a named `IgnoreQueryFilters()` place (counting clients across Gyms, writing the owner Invitation into the new Gym); each bypass is covered by the tests above.
- [ ] Lithuanian errors (exact texts):
  - „Įveskite sporto salės pavadinimą“
- [ ] The Invitation link format is fixed here (base URL from configuration + token), so the Angular page can be added later without an API change.
- [ ] Homework row #19 completed: `Permission` with `|` and `&`, its tests named.
- [ ] `dotnet build` and `dotnet test` pass; earlier tests unchanged.
