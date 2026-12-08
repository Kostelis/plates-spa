# 08: Program list and creation

**What to build:** a coach lists their programs and creates one from Catalogue exercises with double progression parameters; server errors show at the exercise row they belong to. The form is built to be reused for editing in 09. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Programs, Program form).

**Blocked by:** 04.

**Status:** not started

**Branch:** before any change, create `step7-client-programs` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No new npm package.
- [ ] Tests first, shown to the author and approved before implementation, with the section 7 fixtures (program „Jėga A“: squat 3 × 5–8, 60 kg, +5 kg; bench press 3 × 6–10, 47,5 kg, +2,5 kg):
  - `/programs` sends `GET /api/programs` and lists name, exercise count, created date, an edit link; empty: „Programų dar nėra“; „Nauja programa“ opens `/programs/new`;
  - the form loads `GET /api/exercises` for the select; a new row has Deload 10 and Failure limit 2 prefilled;
  - add, remove, move up and down change the rows' order in the request;
  - weights accept a comma or a dot; Deload „10“ is sent as `0.1`, „7,5“ as `0.075`;
  - empty or non-numeric fields are caught before sending; every other rule is left to the server;
  - submit sends `POST /api/programs` with `schemeKey: "double-progression"` and the parameters; success returns to `/programs`;
  - a 400: errors with `exerciseIndex` under that row (e.g. an Increment not a multiple of 2,5 kg), without it above the form; values kept;
  - a client opening `/programs` lands on `/workout`.
- [ ] New UI texts listed for the author's approval.
- [ ] `npm test`, `npm run build`; `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask before committing.

## Implementation notes

(Filled in while the slice is built.)
