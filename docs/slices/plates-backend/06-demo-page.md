# 06: Demo page

**What to build:** a single page served by `Plates.Api` that shows the engine at work, so the lecturer can see what the backend does without reading code. `docker compose up`, open http://localhost:8080, and the section 7 scenario is already filled in. Logging a workout shows each exercise's next Target, decision code, Lithuanian reason, Failure counter and Record. The state carries over, so the lecturer can log several sessions in a row. Invalid input shows the rule 1 errors.

This is an interim demo for the C# homework, not step 5. It has no database, no accounts and no Angular. Step 4 replaces the endpoint with the real workout API, and step 5 replaces the page's seed with demo data in the database (spec, item 8).

**Blocked by:** 05 (Workout validation).

**Status:** done

**Branch:** `plates-demo`, created from an up-to-date `main`. The branch is for the presentation and is not merged. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation (`tests/Plates.Api.Tests`, `WebApplicationFactory`, no PostgreSQL):
  - Section 7 scenario: run the earlier workout (squat 60 × 7, 6, 6; bench 47,5 × 7, 5, 4) from a fresh state, then feed back the returned states and log squat 60 × 8, 8, 8 and bench 47,5 × 7, 5, 4. Expected: squat 65 kg Increase, Record 76,0 kg; bench 42,5 kg Deload, Failure counter 0.
  - A set with 1000 kg returns 400 with „2-osios serijos svoris 1000 kg viršija 500 kg ribą“ and no outcomes.
  - A skipped exercise: only squat is logged, and the response has an outcome for squat only.
  - A workout dated tomorrow returns 400 with the future-date error.
  - The root URL serves the demo page.
- [x] `POST /demo/progress`: a minimal API endpoint, thin. Request: the program (exercise ID, name, scheme key, parameters as JSON), the current state per exercise (Record, scheme state as JSON), the workout date and the logged sets. It maps the request to `WorkoutInput` and the states, calls `ProgressionEngine.Progress` and returns either 400 with the `ValidationError` list or 200 with one outcome per logged exercise (Target, code, reason, Failure counter, Record, scheme state). Weights travel as numbers in kg. Request and response DTOs are `record`s next to the endpoint.
- [x] DI: `DoubleProgressionScheme` registered as `IProgressionScheme`, `ProgressionEngine` as a singleton, `TimeProvider.System`.
- [x] Static files enabled in `Program.cs` (`UseDefaultFiles` + `UseStaticFiles`, part of ASP.NET Core, no package). The page is `src/Plates.Api/wwwroot/index.html`, plain HTML, CSS and JS in one file, no build step and no CDN. UI texts are in Lithuanian.
- [x] The page has:
  - a program panel: squat 3 × 5–8, +5 kg; bench press 3 × 6–10, +2,5 kg;
  - a current state card per exercise: Target, Failure counter, Record;
  - a workout form with one weight × reps row per planned set, pre-filled with the current Target. Sets can be added or removed, so the "extra set" and "fewer sets" cases can be shown;
  - a „Praleisti“ checkbox per exercise: a skipped exercise is left out of the request, gets no history row, and its state card stays as it was (clarified rule 9). If both are skipped, the request is still sent and the page shows whatever the engine returns;
  - a workout date field, defaulting to today, sent as the workout date, so a future date shows the rule 1 error;
  - a „Registruoti treniruotę“ button: on 200 it updates the state cards and adds a row per exercise to a history table (session number, logged sets, decision code, reason, new Target, Record); on 400 it lists the errors next to the exercise and set they belong to;
  - preset buttons that fill the form: „Klaida: 1000 kg“, „Klaida: per daug serijų“, „Riba: 498 + 5 kg“ (squat logged as 498 × 8, 8, 8, so the next Target is capped at 500 kg, RIBA, as in clarified rule 8). A „Iš naujo“ button resets to the seed;
  - a kg/lb toggle for displayed weights. Pounds are formatted on the server by `Weight.ToString("LB", …)`, so the response carries both texts (e.g. `targetText`), and the page does no unit maths.
- [x] The seed is computed, not hard-coded: on load (and on „Iš naujo“) the page posts the section 7 earlier workout from a fresh state, and that becomes history row 0. So squat starts at 60 kg with Record 74,0, and bench at 47,5 kg with Failure counter 1 and Record 58,6, all from the engine.
- [x] State lives in the page only (JS variables, no storage). Reloading starts over.
- [x] README: a "Demo" section with the URL and a three-line walkthrough of the section 7 scenario.
- [ ] `dotnet build` and `dotnet test` pass; earlier tests unchanged. Checked by hand in a browser with `docker compose up`.

## Out of scope

Persistence, accounts, the gym (tenant), several clients, a coach view, a second progression scheme, Angular.

## Deviations

- One extra test, `FormatsTargetAndRecordInKg`, pins the Target and Record texts.
- An exercise with no entry in `states` starts from a fresh state (no Record, no failures), so the seed call sends `states: []`.
- The response's `code` is the English enum name; the page maps it to the Lithuanian names (DIDINTI, RIBA…).
- The form has `novalidate`, so off-step weights and bad reps reach the engine and show the rule 1 errors instead of the browser's own messages.
- No kg/lb toggle: the author dropped it after seeing that it covered only part of the page. Everything is in kg; the approved test `FormatsTargetAndRecordInKgAndLb` became `FormatsTargetAndRecordInKg`, with the author's agreement.
- The history shows each workout's date instead of a session number; the seed workout is dated two days before today. The Record is labelled „Teorinis 1RM (apskaičiuotas)“ on the page, at the author's request.
- Input that cannot become engine input (a negative weight, an unknown scheme, invalid parameters, a duplicate program exercise, missing lists) returns 500, and the page shows a generic error. Proper request validation belongs to step 4.
- Not checked in a browser yet: the Chrome extension was not connected. `docker compose up` was checked with curl, and the page script passes `node --check`.
