# 02: Client's workout page: Targets → form → decisions

**What to build:** a signed-in client sees today's Targets for every exercise of the active program, logs the sets in a form prefilled with the Targets, submits, and reads each exercise's next Target with its decision, reason, Failure counter and Record. This is the section 7 happy path in the browser. Errors, fewer sets and skipping come in 03. Spec: `docs/specs/2026-12-06-plates-client.md`, "Pages".

**Blocked by:** 01 (Skeleton, generated client, login and role routing).

**Status:** done on branch `client-workout-page` (not merged)

**Branch:** before any change, create `client-workout-page` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation, through the one seam, with the section 7 fixtures:
  - the page sends `GET /api/me/targets` and shows, in program order, squat „3 × 5–8“, Target 60 kg, „Rekordas: 74,0 kg“ and bench press „3 × 6–10“, Target 47,5 kg, „Rekordas: 58,6 kg“; an exercise with no Record shows „Rekordo dar nėra“;
  - a scheme key other than `double-progression` shows „{sets} serijos“ and the planned number of rows;
  - each exercise has one row per planned set with the weight prefilled with the Target (shown with a comma) and empty reps;
  - an empty Targets list shows „Jums nepriskirta programa“ and no form;
  - logging squat 60 × 8, 8, 8 and bench press 47,5 × 7, 5, 4 sends one `POST /api/workouts` with a UUID workout ID, the local date with its UTC offset, and both exercises with their sets in order as JSON numbers; a weight typed as „47,5“ or „47.5“ is sent as `47.5`;
  - the submit button is disabled while the request runs, so a double click sends one request;
  - a 201 shows squat 65 kg, DIDINTI, the API's reason text, „Nesėkmių iš eilės: 0“, Record 76,0 kg marked „Naujas rekordas!“; bench press 42,5 kg, MAŽINTI, its reason, Record 58,6 kg without the mark;
  - a 200 (replay) is shown exactly like a 201;
  - each code shows its glossary label (Increase DIDINTI, Limit RIBA, Hold IŠLAIKYTI, Failure NESĖKMĖ, Deload MAŽINTI); the reason is the API's text, never the client's;
  - „Nauja treniruotė“ loads the Targets again, and the next submit carries a new workout ID.
  - *Addition (author, 2026-12-06):* a network error or a 500 on `GET /me/targets` shows „Nepavyko susisiekti su serveriu. Bandykite dar kartą.“ in place of the form, with no retry button.
- [x] The workout ID is made when the Targets load and kept until a save succeeds (03 relies on it for retries).
- [x] Labels and weights use 01's label map and weight helper.
- [x] No backend change. `npm test` and `npm run build` pass in `client/`; `dotnet build` and `dotnet test` still pass; earlier client tests unchanged.
- [x] Summarize the changes and ask the author before committing; show what will be committed.

## Implementation notes

- **Files.** `workout/workout.ts`, `.html`, `.css` replace the placeholder; the route and its guard are unchanged. State in signals: `targets` (null while loading, empty = no program), `loadError`, `entries` (per exercise the Target and its rows as typed text, updated immutably), `saving`, `result`. The workout ID is a plain field: `crypto.randomUUID()` when a non-empty Targets list loads, cleared only by a successful save (03's retries rely on it). The Records before the workout come from `targets`; „Naujas rekordas!“ marks a Record above that one, or the first Record.
- **Shared helpers.** `shared/weight.ts` gained `formatKg` (the number alone, „47,5“, for the prefilled input; `formatWeight` now uses it, output unchanged) and `parseWeight` (`^-?\d+([.,]\d+)?$`, a comma or a dot, the minus kept for the server's negative-weight check; anything else → null). `shared/local-time.ts`: `localDateTimeWithOffset()` → „2026-12-06T18:30:00+02:00“ from the local fields and `getTimezoneOffset()`, taken at submit.
- **02-only stopgap, for 03 to replace:** a weight or reps value that does not parse is sent as JSON `null` (`toSetRequest` in `workout.ts`), and the server's 400 is not shown yet (the error handler only re-enables the button). Slice 03 replaces this with the client checks („Įveskite svorį skaičiumi“, „Įveskite pakartojimų skaičių“, nothing sent) and the error placement.
- **Addition beyond the slice list (author, 2026-12-06):** a failed Targets load (network error, 500, any error) shows `toPageError(e).message` in place of the form, no retry button; one `it.each` test (network error and 500).
- **New UI texts (author-approved):** „Tikslas: {kg}“, „Kitas tikslas: {kg}“, „Išsaugoti treniruotę“, „Treniruotė išsaugota“, the column headers „Serija“, „Svoris, kg“, „Pakartojimai“, the row „{n} serija“, and per input a visually hidden label „{exercise}, {n} serija: svoris“ / „… pakartojimai“ (`.visually-hidden` in `styles.css`). „{sets} serijos“ is the spec's literal wording for any count.
- **Two earlier tests changed (author-approved):** `login.spec.ts` „sends the email and password…“ and `session.spec.ts` „keeps the user signed in after a reload…“ each gained one line, `expectOne('/api/me/targets')` before `verify()`. Both sign in as the client, who lands on `/workout`, which now loads its Targets; that open request would fail `verify()`. Nothing else in them changed; the other 52 earlier tests are untouched.
- **Tests (20 new, approved 2026-12-06)** in `workout/workout.spec.ts`. Fixtures in `src/testing/workout-fixtures.ts` (the section 7 Targets and result, the catalogue IDs, the engine's reason texts); helpers in `src/testing/workout-page.ts` (`openWorkoutPage`, `weightField`/`repsField`, `logReps`, `typeWeight`, `logSection7Workout`, `blockText` reads an exercise's `<article>` by its heading, `respondCreated` answers 201 since the harness's `respond` answers successes with 200). `app-harness.ts` and `fixtures.ts` unchanged. The workout ID test stubs `crypto.randomUUID` with `vi.spyOn`.
- **Time zone in tests.** `useTimeZone('Europe/Vilnius')` / `restoreTimeZone()` (in `workout-page.ts`) set `process.env.TZ`, which Node 24 applies at once, also inside the Vitest worker (checked: −120 and 300 minutes for Vilnius and New York); with `Date` faked at 16:30Z the request carries „2026-12-06T18:30:00+02:00“. The project has no `@types/node`, so `process` is reached through a typed `globalThis` cast rather than a new package (author-approved).
- **Review fixes (author, 2026-12-06).** While the Targets load (first open and after „Nauja treniruotė“) the page shows „Kraunama…“ and no form (new UI text; one new test, approved: 21 in `workout.spec.ts`). `entries` is a `linkedSignal` derived from `targets` (`toEntries`), so `load()` only sets `targets` and the form resets whenever the Targets load, while the rows stay writable for 03's row changes; the workout ID stays a plain field, since only a successful save clears it. The result's exercise names are `<h3>` under „Treniruotė išsaugota“.
- **Checks.** `npm test` 75/75 after the review fixes (74/74 before), `npm run build` without warnings; `dotnet build` 0 warnings; engine 173/173, API 324/324 (no backend change).
