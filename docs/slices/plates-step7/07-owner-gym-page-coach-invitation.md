# 07: Owner's Gym page and the coach's client invitation

**What to build:** the owner sees the Plan's usage, invites a coach or a client (choosing the client's coach), lists pending Invitations and revokes them. A coach invites a client from the client list. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Owner, Coach's invitation).

**Blocked by:** 02 (`coachId`, `GET /coaches`, the list's `coach`) and 04.

**Status:** done

**Branch:** before any change, create `step7-client-owner-invitations` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No new npm package.
- [x] Tests first, shown to the author and approved before implementation:
  - `/gym` sends `GET /api/gym` and shows the Gym name, Plan and „Klientai: {users}, laukiantys kvietimai: {pending}, iš viso {count} iš {limit}“ (unlimited without the limit);
  - „Pakviesti trenerį“ sends `POST /api/invitations` `{ role: "coach" }`, shows the link with „Kopijuoti“ and reloads usage and list;
  - „Pakviesti klientą“ shows a coach select from `GET /api/coaches`; an owner who is also a coach has themselves preselected; sends `{ role: "client", coachId }`;
  - an owner without the coach role sending no coach gets the server's „Pasirinkite trenerį“ under the select;
  - the limit 400 shows its `detail` („Pasiekta plano klientų riba (5)…“);
  - the pending list from `GET /api/invitations`: role, inviter (or „Administratorius“), the client's coach, „Galioja iki“; „Atšaukti“ sends `DELETE /api/invitations/{id}` and reloads; a 400 or 404 shows its `detail`;
  - on `/clients`, „Pakviesti klientą“ sends `{ role: "client" }` (no `coachId`) and shows the link; earlier client-list tests unchanged.
- [x] New UI texts listed for the author's approval.
- [x] `npm test`, `npm run build`; `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask before committing.

## Implementation notes

- Pages: `client/src/app/gym/gym.{ts,html,css}` (replaces the slice 04 placeholder; the heading „Sporto salė“ shows while loading, so `navigation.spec.ts` is unchanged) and „Pakviesti klientą“ on `client/src/app/clients/client-list.{ts,html,css}`. No package.
- Tests (approved 2026-12-09 with the UI texts): `gym/gym.spec.ts` (15, plus 2 for the review fixes below), `clients/client-invitation.spec.ts` (2, a new file so the approved `client-list.spec.ts` is unchanged), fixtures `testing/gym-fixtures.ts`. `testing/app-harness.ts` gains `respondCreated` (201) and `respondNoContent` (204); nothing in it changes. The limit test covers a client Invitation only: the API checks the limit only for the client role (author's fix).
- Approved texts: „Planas: {Plan}“ (the Plan names of slice 06); „Klientai: {users}, laukiantys kvietimai: {pending}, iš viso {count} iš {limit}“, without „iš {limit}“ on the unlimited Plan; „Naujas kvietimas“, „Laukiantys kvietimai“; select „Treneris“ with an empty option „—“; „Trenerio kvietimo nuoroda“, „Kliento kvietimo nuoroda“; table „Rolė“, „Pakvietė“, „Treneris“, „Galioja iki“; roles „Klientas“, „Treneris“, „Savininkas“ (joined „, “); „Administratorius“; „Laukiančių kvietimų nėra“.
- **Shared link box:** slice 06's link box with „Kopijuoti“ moved from `admin/admin-gyms` into `shared/invitation-link.ts` (used by `/admin/gyms`, `/gym` and `/clients`); `admin-gyms.spec.ts` passes unchanged. The Plan names moved to `shared/plans.ts` and the one-line error helper `messageOf` to `api/api-errors.ts`, both shared with the admin page.
- **Session:** `SessionUser` gains `userId` (from `GET /me`), so the page can preselect an owner who is also a coach; a session stored before has none and preselects nobody.
- **Approved change to a slice 05 test (author's consent 2026-12-09):** `auth.interceptor.spec.ts` signs in as `coachOwnerMe` instead of `ownerMe`. The owner now lands on `/gym`, which sends its own `GET /api/invitations`, so `expectOne` found two requests. Test name, token and assertion unchanged.
- The coach select is loaded once; usage and the list reload after each created or revoked Invitation (`switchMap`, so an older answer cannot overwrite a newer one).
- **Review fixes (/code-review):** a failed reload no longer replaces the page (the new link stays; the message shows above the list; only the first load's failure replaces the page); a revoke answered 400 or 404 shows the `detail` and also reloads, since the row is out of date. Left as nits: a 400 with both `coachId` and other field errors shows only the coach's; load failures without `detail` show the unreachable text (as on the other pages); the field error under the select has no `role="alert"` (as on the admin page).
- **Review fixes (/review-changes, author's decisions 2026-12-09):** starting an invite clears an earlier revoke error; the role names live once in `shared/roles.ts` (`roleName`, lower-cased on the accept page, its texts and tests unchanged); `respondCreated` lives only in `app-harness.ts` (`workout-page.ts` re-exports it; the local copy in `admin-gyms.spec.ts` removed with the author's consent, no assertion changed); `revoking` is a boolean; `invite()` takes `CreateInvitationRequest`. Left by decision: a failed `GET /coaches` on the first load replaces the page like the other loads; the coach preselection stays set when the list arrives.

## Deviations

- One approved slice 05 test changed (`auth.interceptor.spec.ts`, `ownerMe` → `coachOwnerMe`), with the author's consent: the owner's new start page sends its own `GET /api/invitations`.
- Beyond the slice: the link box, Plan names and `messageOf` are shared with the admin page (slice 06 code moved, its tests unchanged); `SessionUser` stores `userId` for the coach preselection; a revoke answered 400 or 404 also reloads the list (review fix).
