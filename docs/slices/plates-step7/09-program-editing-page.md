# 09: Program editing page

**What to build:** a coach opens a program from the list, changes it in 08's form and saves it with `PUT /programs/{id}`; the page explains that changes apply from the next workout and keep Targets and Records. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Program form).

**Blocked by:** 03 (`PUT /programs/{id}`) and 08 (the form).

**Status:** done

**Branch:** before any change, create `step7-client-program-editing` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No new npm package.
- [x] Tests first, shown to the author and approved before implementation:
  - `/programs/{id}` loads `GET /api/programs` and `GET /api/exercises` and fills the form from the program (Deload shown as a percent, weights with a comma);
  - a program not in the list shows „Programa nerasta“ and no form;
  - the note about changes from the next workout is shown;
  - submit sends `PUT /api/programs/{id}` with the edited body; success returns to `/programs`;
  - 400 errors as in 08; 404 and 409 show the API's `detail` and keep the form;
  - 08's tests stay unchanged.
- [x] New UI texts listed for the author's approval.
- [x] `npm test`, `npm run build`; `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask before committing.

## Implementation notes

- One `ProgramForm` for both routes; `programId` from the route snapshot (null on `/programs/new`) chooses the heading, the loading and `programsPOST` or `programsPUT`.
- Approved texts (2026-12-09): heading and tab title „Programos redagavimas“, the note word for word from the spec; „Programa nerasta“ is the API's text.
- Rows from stored parameters: whole numbers with `String`, weights with `formatKg` (exact, the weight step is 0,5 kg), the Deload fraction as a percent by shifting the decimal point in the text (`fractionToPercent`, the inverse of `percentToFraction`; 0.07 × 100 is 7.000000000000001 in floating point).
- Tests: `program-edit.spec.ts` (17), helpers in `testing/program-form-page.ts`; `program-form.spec.ts` (08) unchanged and keeps its own helpers (author's decision).
- Client tests 275 (258 + 17).
- Review fixes (2026-12-09, /review-changes): `settled` builds its message with `messageOf(toPageError(error))`, so both load paths of the form follow one message rule; one `DoubleProgressionParameters` interface (mirrors src/Plates.Engine/DoubleProgressionParameters.cs) types both the stored parameters read into a row and the parameters sent. Clarify answer: one `ProgramForm` stays, since the spec defines a single Program form for `/programs/new` and `/programs/:programId` and slice 10 adds no program pages. No test changes.

## Deviations

- The two loads use `settled` (moved from `client-decisions.ts` to `api/settled.ts`, now shared) instead of a plain `forkJoin`: with a plain `forkJoin`, a failed `GET /programs` cancels `GET /exercises`, and the approved test answers both. The client decisions page behaves as before.
