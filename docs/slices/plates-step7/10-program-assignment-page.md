# 10: Assigning a program to a client

**What to build:** from the client list, a coach opens „Keisti programą“ for a client, sees the current program, picks one of their programs, reads the reset warning and assigns it. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Assignment).

**Blocked by:** 08 (programs can be created in the browser; the program list fixtures).

**Status:** not started

**Branch:** before any change, create `step7-client-assignment` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No new npm package.
- [ ] Tests first, shown to the author and approved before implementation:
  - each client list row has „Keisti programą“ linking to `/clients/{id}/program`; earlier client-list tests unchanged;
  - the page loads `GET /api/clients` and `GET /api/programs`, shows the client's name and current program or „Programa nepriskirta“, the coach's programs as radio options with the current one selected, and the reset warning;
  - „Priskirti“ sends `PUT /api/clients/{id}/program` `{ programId }` and returns to `/clients`; the button is disabled while waiting;
  - 404 („Klientas nerastas“, „Programa nerasta“) and 409 („Kliento programa ką tik pakeista…“) show the API's `detail`;
  - no programs: „Programų dar nėra“ with a link to `/programs/new`.
- [ ] New UI texts listed for the author's approval.
- [ ] `npm test`, `npm run build`; `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask before committing.

## Implementation notes

(Filled in while the slice is built.)
