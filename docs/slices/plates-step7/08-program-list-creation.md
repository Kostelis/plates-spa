# 08: Program list and creation

**What to build:** a coach lists their programs and creates one from Catalogue exercises with double progression parameters; server errors show at the exercise row they belong to. The form is built to be reused for editing in 09. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Programs, Program form).

**Blocked by:** 04.

**Status:** done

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

- Pages: `client/src/app/programs/program-list.{ts,html,css}` (replaces the slice 04 placeholder; the heading „Programos“ shows while loading, so `navigation.spec.ts` is unchanged) and `client/src/app/programs/program-form.{ts,html,css}` at `/programs/new` (`roleGuard('coach')`, title „Nauja programa · Plates“). No package.
- Tests (approved 2026-12-09 with the UI texts): `programs/program-list.spec.ts` (6), `programs/program-form.spec.ts` (20, 23 runs with the Deload `it.each`), fixtures `testing/program-fixtures.ts`. No approved test changed.
- Approved texts: list „Pavadinimas“, „Pratimai“, „Sukurta“, „Redaguoti“, „Nauja programa“, „Programų dar nėra“; form „Nauja programa“, „Pratimas Nr. {n}“, „Pavadinimas“, „Pratimas“ (empty option „—“), „Serijos“, „Min. pakartojimų“, „Maks. pakartojimų“, „Pradinis svoris, kg“, „Prieaugis, kg“, „Mažinimo dydis, %“, „Nesėkmių riba“, „Pridėti pratimą“, „Aukštyn“, „Žemyn“, „Pašalinti“, „Išsaugoti“, „Atšaukti“; client checks „Programos pavadinimas negali būti tuščias“ (the API's text), „Pasirinkite pratimą“, „Įveskite sveikąjį skaičių“, „Įveskite svorį skaičiumi“ (the workout form's), „Įveskite procentus skaičiumi“.
- **Deload percentage:** converted to a fraction by moving the decimal point in the typed text („2,3“ → 0.023), never by dividing, so no floating-point residue is sent.
- **Row errors follow the row:** each row has a key; a 400 item's `exerciseIndex` is mapped to the key of the row sent at that index, so moving a row keeps its error with it.
- **Author's decisions (2026-12-09):** a name of only spaces passes the client check and the server's trimmed check answers it (above the form); „Redaguoti“ links `/programs/{id}`, which falls through to the start page until slice 09 adds the route.
- **Pre-commit check (/code-review medium):** the two findings above were already the author's decisions, kept. Left as nits: an ASP.NET keyed 400 (`fieldErrors`) shows one line above the form (as `messageOf` does elsewhere; the form always sends numbers, so binding errors are not expected); a whole number too large for `int` is sent as typed, and the engine answers „Netinkami schemos parametrai“ under that row (checked in `ProgressionSchemeBase`/`DoubleProgressionScheme`), no 500.
- **Review fixes (/review-changes, author's decisions 2026-12-09):** the server-error placement is a pure `place(error, sent)` returning `{ byRow, above }`, set by `save` (as `workout.ts`); the prefill is named `DEFAULT_DELOAD_PERCENT`/`DEFAULT_FAILURE_LIMIT`, pointing to the engine's defaults; `NAME_REQUIRED` notes it mirrors `ProgramEndpoints.NameRequired`; `ENTER_WEIGHT` lives once in `shared/weight.ts`, used by the workout and program forms; `toExerciseRequest` calls each parser directly. No test changed.

## Deviations

- None.
