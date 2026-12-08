# 09: Program editing page

**What to build:** a coach opens a program from the list, changes it in 08's form and saves it with `PUT /programs/{id}`; the page explains that changes apply from the next workout and keep Targets and Records. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Program form).

**Blocked by:** 03 (`PUT /programs/{id}`) and 08 (the form).

**Status:** not started

**Branch:** before any change, create `step7-client-program-editing` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No new npm package.
- [ ] Tests first, shown to the author and approved before implementation:
  - `/programs/{id}` loads `GET /api/programs` and `GET /api/exercises` and fills the form from the program (Deload shown as a percent, weights with a comma);
  - a program not in the list shows „Programa nerasta“ and no form;
  - the note about changes from the next workout is shown;
  - submit sends `PUT /api/programs/{id}` with the edited body; success returns to `/programs`;
  - 400 errors as in 08; 404 and 409 show the API's `detail` and keep the form;
  - 08's tests stay unchanged.
- [ ] New UI texts listed for the author's approval.
- [ ] `npm test`, `npm run build`; `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask before committing.

## Implementation notes

(Filled in while the slice is built.)
