# 05: Accept-invitation page

**What to build:** the link `{BaseUrl}/invite/{token}` opens a public page that names the Gym and role(s); the invitee enters name, email and password, joins, is signed in and lands on their start page. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Accept).

**Blocked by:** 04 (start pages, dictionary field errors).

**Status:** done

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

- Page `client/src/app/invite/accept-invitation.{ts,html,css}`, route `invite/:token` without a guard. The lookup runs on load and again when another link opens in the same tab; any failure (404, 409, 410, unreachable) shows the message under the heading „Kvietimas“ and no form.
- Accept: the empty-field texts are caught in the client (name and email trimmed, the password as typed). On 200 the token is stored with `Session.begin` (replacing any session in the tab), then `GET /me`, then `startPageFor`, as the login page does. Until the 200, an existing session is untouched; if `GET /me` fails after it, see the „Paskyra sukurta …“ note below. A 400's `{ field: [messages] }` shows under name, email and password; a field's server message clears when the field is edited.
- `auth.interceptor.ts`: `isPublic` skips the token for login, `GET …/invitations/{token}` and `POST …/invitations/{token}/accept`, so the page works in a tab signed in as someone else or with an expired session (without it, an expired session would send the invitee to login). The inviter's calls on the same path (list, create, `DELETE /invitations/{id}`) keep the token; `auth.interceptor.spec.ts` (3 cases, approved 2026-12-09) proves it.
- `toPageError` shows the `detail` of a 410 too (status list 400, 401, 404, 409, 410).
- The expiry shows as `yyyy-MM-dd HH:mm` in the browser's time zone; the role names follow the API's order (`client`, `coach`, `owner`).
- `InvitationSettings.BaseUrl` comment now names the accept page. No npm or NuGet package.
- Review fixes: the token comes from `paramMap`, so a second link opened in the same tab (the router reuses the component) loads that Invitation afresh; an expired session in the tab is ended quietly on load, so the header does not show the old user; the heading „Kvietimas“ shows while the lookup runs.
- Account created but `GET /me` failed (review finding, author's decision 2026-12-09): the half-begun session ends as before, the form closes and the page shows „Paskyra sukurta. Prisijunkite su savo el. paštu ir slaptažodžiu.“ with a link „Prisijungti“ to `/login`; a 401 there is left to the interceptor, which opens the login page, and its „Sesija baigėsi…“ notice stays (review of 2026-12-09). The `GET /me` failure has its own handler inside the accept's `switchMap`, so the outer handler covers only the accept's failures.
- Tests: 19 in `accept-invitation.spec.ts` and 3 in `auth.interceptor.spec.ts`, approved by the author before the implementation, plus one added after the review (accept 200, `GET /me` fails on the network → the text, the link, no form, nothing stored); no approved test changed.

## Deviations

- Added at the author's request: `auth/auth.interceptor.spec.ts` (the token still goes with the inviter's invitation calls), not in the slice's test list.
- A 404 on accept (the Invitation is gone) also hides the form, as 409 and 410 do; the slice names only 409 and 410.
- Texts approved after the review (2026-12-09): the browser tab title „Kvietimas · Plates“, the heading „Kvietimas“ (while loading, above a closed link's message and after the account is created), „Paskyra sukurta. Prisijunkite su savo el. paštu ir slaptažodžiu.“ and the link „Prisijungti“.
- Added after the review: the test and the „Paskyra sukurta …“ state above; the 404-on-accept deviation approved 2026-12-09.
- Approved test changed with the author's consent (review of 2026-12-09): the accept-failure `it.each` in `accept-invitation.spec.ts` gains the row `[404, 'Kvietimas nerastas']`, so the 404-on-accept deviation is tested.
