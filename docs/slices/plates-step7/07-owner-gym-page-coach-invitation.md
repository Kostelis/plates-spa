# 07: Owner's Gym page and the coach's client invitation

**What to build:** the owner sees the Plan's usage, invites a coach or a client (choosing the client's coach), lists pending Invitations and revokes them. A coach invites a client from the client list. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Owner, Coach's invitation).

**Blocked by:** 02 (`coachId`, `GET /coaches`, the list's `coach`) and 04.

**Status:** not started

**Branch:** before any change, create `step7-client-owner-invitations` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No new npm package.
- [ ] Tests first, shown to the author and approved before implementation:
  - `/gym` sends `GET /api/gym` and shows the Gym name, Plan and „Klientai: {users}, laukiantys kvietimai: {pending}, iš viso {count} iš {limit}“ (unlimited without the limit);
  - „Pakviesti trenerį“ sends `POST /api/invitations` `{ role: "coach" }`, shows the link with „Kopijuoti“ and reloads usage and list;
  - „Pakviesti klientą“ shows a coach select from `GET /api/coaches`; an owner who is also a coach has themselves preselected; sends `{ role: "client", coachId }`;
  - an owner without the coach role sending no coach gets the server's „Pasirinkite trenerį“ under the select;
  - the limit 400 shows its `detail` („Pasiekta plano klientų riba (5)…“);
  - the pending list from `GET /api/invitations`: role, inviter (or „Administratorius“), the client's coach, „Galioja iki“; „Atšaukti“ sends `DELETE /api/invitations/{id}` and reloads; a 400 or 404 shows its `detail`;
  - on `/clients`, „Pakviesti klientą“ sends `{ role: "client" }` (no `coachId`) and shows the link; earlier client-list tests unchanged.
- [ ] New UI texts listed for the author's approval.
- [ ] `npm test`, `npm run build`; `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask before committing.

## Implementation notes

(Filled in while the slice is built.)
