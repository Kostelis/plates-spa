# 10: Owner invites coaches

**What to build:** a gym owner creates coach Invitation links, sees the pending Invitations of their own Gym, and revokes one while it is pending. Which role an Invitation may carry depends on the inviter's permissions; the Gym is always the inviter's own, taken from the JWT. After this slice the full admin → owner → coach path works end to end.

**Blocked by:** 09 (Accept an invitation).

**Status:** todo

**Branch:** before any change, create `owner-invites-coaches` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation:
  - end to end: the administrator creates a Gym, the owner accepts and logs in, invites a coach, the coach accepts and logs in, and `GET /me` shows the coach role in the same Gym;
  - `POST /invitations` by an owner with role coach → 201 with the link; the Invitation is pending, expires in 7 days and has the owner as inviter;
  - a coach (without the owner role) or a client inviting a coach → 403; an owner inviting the owner or administrator role → 400 with the error below;
  - `GET /invitations` lists only the caller's Gym's pending Invitations (not accepted, revoked or expired ones);
  - `DELETE /invitations/{id}` revokes a pending Invitation, after which accepting it gives „Kvietimas atšauktas“; revoking an accepted one → 400 with the error below;
  - gym isolation: an owner of gym B gets an empty list from `GET /invitations` while gym A has pending ones, and `DELETE` of gym A's Invitation → 404 with gym A's Invitation unchanged; the created Invitation's `TenantId` is the caller's even if the body carries another.
- [ ] `POST /invitations` (body: role), `GET /invitations`, `DELETE /invitations/{id}`, protected by the `Permission` mechanism from slice 08. The role → allowed Invitation roles rule lives in one place, so slice 11 adds client Invitations by extending it. No new `IgnoreQueryFilters()` call.
- [ ] Lithuanian errors (exact texts):
  - „Šios rolės kviesti negalima“
  - „Atšaukti galima tik laukiantį kvietimą“
- [ ] `dotnet build` and `dotnet test` pass; earlier tests unchanged.
