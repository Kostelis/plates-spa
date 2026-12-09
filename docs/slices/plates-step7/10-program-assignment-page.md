# 10: Assigning a program to a client

**What to build:** from the client list, a coach opens „Keisti programą“ for a client, sees the current program, picks one of their programs, reads the reset warning and assigns it. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Assignment).

**Blocked by:** 08 (programs can be created in the browser; the program list fixtures).

**Status:** done

**Branch:** before any change, create `step7-client-assignment` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No new npm package.
- [x] Tests first, shown to the author and approved before implementation:
  - each client list row has „Keisti programą“ linking to `/clients/{id}/program`; earlier client-list tests unchanged;
  - the page loads `GET /api/clients` and `GET /api/programs`, shows the client's name and current program or „Programa nepriskirta“, the coach's programs as radio options with the current one selected, and the reset warning;
  - „Priskirti“ sends `PUT /api/clients/{id}/program` `{ programId }` and returns to `/clients`; the button is disabled while waiting;
  - 404 („Klientas nerastas“, „Programa nerasta“) and 409 („Kliento programa ką tik pakeista…“) show the API's `detail`;
  - no programs: „Programų dar nėra“ with a link to `/programs/new`.
- [x] New UI texts listed for the author's approval.
- [x] `npm test`, `npm run build`; `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask before committing.

## Implementation notes

- Tests approved by the author 2026-12-09: 1 in `client-list.spec.ts`, 16 in `program-assignment.spec.ts`; helpers `openAssignment`, `rowLink`, `programOption`, `chooseProgram`, `programOptions` in `testing/coach-pages.ts`, `ASSIGNMENT_CHANGED` and `assignmentUrl` in `testing/coach-fixtures.ts`.
- Texts approved: „Dabartinė programa: {name}“ (or „Programa nepriskirta“), the fieldset legend „Pasirinkite programą“ (the API's text), tab title „Programos priskyrimas · Plates“; „Keisti programą“, the warning and „Priskirti“ from the spec. Reused: „Programų dar nėra“, „Nauja programa“, „← Visi klientai“, „Kraunama…“, „Klientas nerastas“.
- Author's decisions (beyond the slice): „Priskirti“ is disabled while no program is chosen (a client without a program), so the server's „Pasirinkite programą“ is not reached; a client not in `GET /clients` shows „Klientas nerastas“ and no form, as the edit page does for a missing program; after a 404 or 409 the page stays and the button is enabled again. The radio list is a `<fieldset>` with that legend.
- `ProgramAssignment` (`clients/program-assignment.*`) loads both lists with `settled` + `forkJoin`, as the decisions page does; the generated `ProgramsClient.program` sends the PUT (NSwag puts it under the `Programs` tag). The warning and the form are hidden when the coach has no programs.
- No npm or NuGet package. Client 275 → 292 tests.
- Review (author's answers 2026-12-09): fixed: `selected` is now a `linkedSignal` derived from the loaded client's current program instead of being set in the load code, so it follows the page state; the `openAssignment` comment in `testing/coach-pages.ts` now says it goes to the URL directly (the click path is tested in `client-list.spec.ts`), comment only, with the author's consent. Left: the empty column header next to „Keisti programą“, the same as `gym.html` and `program-list.html`, so no new text; „Programa nepriskirta“ stays inline in both templates, since it is the spec's label used once in each and a shared constant is not worth it.
