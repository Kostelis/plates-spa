# 10: Owner invites coaches

**What to build:** a gym owner creates coach Invitation links, sees the pending Invitations of their own Gym, and revokes one while it is pending. Which role an Invitation may carry depends on the inviter's permissions; the Gym is always the inviter's own, taken from the JWT. After this slice the full admin → owner → coach path works end to end.

**Blocked by:** 09 (Accept an invitation).

**Status:** done

**Branch:** before any change, create `owner-invites-coaches` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation:
  - end to end: the administrator creates a Gym, the owner accepts and logs in, invites a coach, the coach accepts and logs in, and `GET /me` shows the coach role in the same Gym;
  - `POST /invitations` by an owner with role coach → 201 with the link; the Invitation is pending, expires in 7 days and has the owner as inviter;
  - a coach (without the owner role) or a client inviting a coach → 403; an owner inviting the owner or administrator role → 400 with the error below;
  - `GET /invitations` lists only the caller's Gym's pending Invitations (not accepted, revoked or expired ones);
  - `DELETE /invitations/{id}` revokes a pending Invitation, after which accepting it gives „Kvietimas atšauktas“; revoking an accepted one → 400 with the error below;
  - gym isolation: an owner of gym B gets an empty list from `GET /invitations` while gym A has pending ones, and `DELETE` of gym A's Invitation → 404 with gym A's Invitation unchanged; the created Invitation's `TenantId` is the caller's even if the body carries another.
- [x] `POST /invitations` (body: role), `GET /invitations`, `DELETE /invitations/{id}`, protected by the `Permission` mechanism from slice 08. The role → allowed Invitation roles rule lives in one place, so slice 11 adds client Invitations by extending it. No new `IgnoreQueryFilters()` call.
- [x] Lithuanian errors (exact texts):
  - „Šios rolės kviesti negalima“
  - „Atšaukti galima tik laukiantį kvietimą“
- [x] `dotnet build` and `dotnet test` pass; earlier tests unchanged.

## Notes

- Wire contract (approved with the test list). All errors are ProblemDetails; the Gym comes only from the JWT.
  - `POST /invitations` with `{ role }` → 201 `{ id, roles, expiresAt, link }` (the shape of the admin's `ownerInvitation`, no `Location` header). A role that cannot be invited (missing, null, empty, `owner`, `platform-admin`, wrong case, unknown) → 400 validation problem with key `role`: „Šios rolės kviesti negalima“. Any extra field (e.g. `tenantId`) is ignored.
  - `GET /invitations` (owner) → 200 `[{ id, roles, invitedBy: { id, displayName } | null, createdAt, expiresAt }]`, newest first: pending and unexpired only. No link: only the token hash is stored, so the link is shown once, in the `POST` response. `invitedBy` is read through the gym filter, so it is null for the administrator's owner Invitation (the administrator has no Gym).
  - `DELETE /invitations/{id:guid}` (owner) → 204. Unknown ID or another Gym's Invitation → 404 „Kvietimas nerastas“. Accepted, revoked or expired (still `Pending` in the database) → 400 problem „Atšaukti galima tik laukiantį kvietimą“: what the list does not show cannot be revoked.
- **Routes and anonymous access.** One `/invitations` group with no auth convention: `AllowAnonymous()` overrides any authorization requirement, so it sits on `GET /invitations/{token}` and `POST /invitations/{token}/accept` only, and each inviter endpoint sets its own permission. `NewEndpoints_WithoutToken_Return401` guards it (checked to fail when the group is anonymous). `GET /invitations` vs `GET /invitations/{token}` differ in segment count; `DELETE /invitations/{id:guid}` differs in method; `POST /invitations` vs `POST /invitations/{token}/accept` differ in segment count.
- **Who may invite whom: `Invitations/InvitableRoles.cs`**, the one place for the rule: invitable role → the `Permission` the inviter needs (today only `coach` → `InviteCoaches`). `AnyInvitePermission` is the OR of its values.
- **`POST /invitations` order** (slice 11 extends it):
  - gate: `RequireAnyPermission(InvitableRoles.AnyInvitePermission)` runs first (no token → 401, none of the flags → 403), so the administrator and clients never reach code that reads `TenantId`;
  - (a) role not in `InvitableRoles` → 400 on `role`, whoever the caller is;
  - (b) caller's flags do not cover the role's permission → 403 (unreachable today: the gate only admits `InviteCoaches`, the only invitable role's flag);
  - (c) insert with `TenantId` from `GymContext` and the caller as inviter.
- **Slice 11:** add `[Roles.Client] = Permission.InviteClients` to `InvitableRoles`. Coaches then pass the gate; an owner without the coach role inviting a client gets 403 at (b); the client-limit check goes between (b) and (c) for the client role. Whether coaches may list and revoke (their own) client Invitations is slice 11's decision; here `GET` and `DELETE` need `InviteCoaches` (owner). `Create_ByOwner_WithRoleThatCannotBeInvited_Returns400` deliberately has no `client` row, since its answer changes in slice 11.
- **Revoke** is one conditional `UPDATE … SET Status = 'Revoked' WHERE Id = … AND Status = 'Pending' AND ExpiresAt > now` through the gym filter (EF Core applies query filters to `ExecuteUpdate`), so another Gym's row is never touched and it cannot both succeed with a concurrent accept. When it updates nothing, a filtered read decides between 404 and 400. No new `IgnoreQueryFilters()` call.

## Deviations

- **`RequireAnyPermission`** (approved with the contract): a second extension next to `RequirePermission`, granting when at least one flag matches, used only as the `POST /invitations` gate. Both now read the role claims through one private helper; `RequirePermission`'s behaviour is unchanged.
- **Test fixture:** only the doc comment of `SeedInvitationAsync` changed (it is still needed for states and inviters `POST /invitations` cannot produce). Earlier tests unchanged.
- **Tests that passed on first run** (the behaviour came with an earlier cycle): `Create_CoachRole_ByCoachClientOrAdmin_Returns403` (the gate), `Create_IgnoresTenantIdInBody_…` (the body has no Gym field), the end-to-end test and `NewEndpoints_WithoutToken_Return401`; the last was checked by putting `AllowAnonymous()` back on the group, which fails all three cases.
- **`Invitation.PendingAt(now)`** (after review): the one definition of "still usable" (pending and `ExpiresAt > now`), used by the list, revoke and accept's claiming update (slice 09 code), so the list and revoke cannot disagree about expiry. `UnusableProblem` stays in memory, since it tells accepted, revoked and expired apart, and points to it. No test changes.
