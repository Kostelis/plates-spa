# 02: Client's workout page: Targets → form → decisions

**What to build:** a signed-in client sees today's Targets for every exercise of the active program, logs the sets in a form prefilled with the Targets, submits, and reads each exercise's next Target with its decision, reason, Failure counter and Record. This is the section 7 happy path in the browser. Errors, fewer sets and skipping come in 03. Spec: `docs/specs/2026-12-06-plates-client.md`, "Pages".

**Blocked by:** 01 (Skeleton, generated client, login and role routing).

**Status:** todo

**Branch:** before any change, create `client-workout-page` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation, through the one seam, with the section 7 fixtures:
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
- [ ] The workout ID is made when the Targets load and kept until a save succeeds (03 relies on it for retries).
- [ ] Labels and weights use 01's label map and weight helper.
- [ ] No backend change. `npm test` and `npm run build` pass in `client/`; `dotnet build` and `dotnet test` still pass; earlier client tests unchanged.
- [ ] Summarize the changes and ask the author before committing; show what will be committed.
