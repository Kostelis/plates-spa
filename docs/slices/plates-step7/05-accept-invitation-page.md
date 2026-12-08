# 05: Accept-invitation page

**What to build:** the link `{BaseUrl}/invite/{token}` opens a public page that names the Gym and role(s); the invitee enters name, email and password, joins, is signed in and lands on their start page. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Accept).

**Blocked by:** 04 (start pages, dictionary field errors).

**Status:** not started

**Branch:** before any change, create `step7-client-accept-invitation` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No new npm package.
- [ ] Tests first, shown to the author and approved before implementation:
  - sends `GET /api/invitations/{token}` without `Authorization`; shows „Kvietimas į {Gym}“, the role(s) in Lithuanian and the expiry;
  - 404, 409 and 410 show the API's `detail` („Kvietimas nerastas“, „Kvietimas jau panaudotas“, „Kvietimo galiojimas baigėsi“, „Kvietimas atšauktas“) and no form;
  - empty fields are caught before sending („Įveskite vardą“, „Įveskite el. paštą“, „Įveskite slaptažodį“);
  - submit sends `POST /api/invitations/{token}/accept` with name, email, password; the button is disabled while waiting;
  - a 400's field errors show under name, email, password;
  - 200: the token is stored as at login, `GET /api/me` follows, and a client lands on `/workout`, a coach on `/clients`, an owner on `/gym`;
  - a tab already signed in as someone else: the page still works and accepting replaces that session;
  - 409 or 410 on accept (used or revoked meanwhile) shows the `detail`.
- [ ] `/invite/:token` has no guard. The `InvitationSettings` comment about the deferred page is updated.
- [ ] New UI texts listed for the author's approval.
- [ ] `npm test`, `npm run build`; `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask before committing.

## Implementation notes

(Filled in while the slice is built.)
