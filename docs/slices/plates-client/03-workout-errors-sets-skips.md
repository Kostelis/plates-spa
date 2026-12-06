# 03: Workout errors, fewer sets and skipped exercises

**What to build:** when the server rejects a workout, the client sees every rule 1 error at the set or exercise it belongs to, keeps what they typed, and can submit again. The section 7 rejection of a 1000 kg set works in the browser. The client can also log fewer sets than planned and skip an exercise. Spec: `docs/specs/2026-12-06-plates-client.md`, "Pages" (workout page).

**Blocked by:** 02 (Client's workout page).

**Status:** done on branch `client-workout-errors` (not merged)

**Branch:** before any change, create `client-workout-errors` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation, through the one seam:
  - a 400 whose `errors` has „2-osios serijos svoris 1000 kg viršija 500 kg ribą“ for squat set 2 shows it under that row; the form keeps every typed value; nothing of the result is shown;
  - an error with an exercise ID and no set number shows under that exercise (e.g. „Pratime atlikta 4 serijos, programoje numatytos 3“); an error with neither shows above the form (e.g. the future date error); several errors all show at once;
  - a request error with an exercise index shows under the exercise at that position of the sent request;
  - a 400 with only `detail` (e.g. „Jums nepriskirta programa“) shows it above the form;
  - a 409 shows its `detail` („Tuo pačiu metu išsaugota kita treniruotė. Pateikite treniruotę dar kartą.“) above the form, and the next submit reuses the same workout ID;
  - a network error or a 500 shows „Nepavyko susisiekti su serveriu. Bandykite dar kartą.“, keeps the form, and a retry reuses the same workout ID;
  - submitting again after a rejection clears the old errors;
  - empty reps shows „Įveskite pakartojimų skaičių“ at the row and sends nothing; a weight that is not a number shows „Įveskite svorį skaičiumi“ and sends nothing; values the server checks (e.g. 1000 kg, 60 reps) are sent unchanged;
  - removing the last row sends fewer sets; rows can be removed down to one and added back up to the planned count, never beyond;
  - „Praleisti pratimą“ leaves that exercise out of the request; skipping every exercise shows „Pažymėkite bent vieną pratimą“ and sends nothing;
  - the result after a save with a skipped exercise lists only the logged ones.
- [x] Error placement uses 01's error function; the API's texts are shown as received.
- [x] No backend change. `npm test` and `npm run build` pass in `client/`; `dotnet build` and `dotnet test` still pass; earlier client tests unchanged.
- [x] Summarize the changes and ask the author before committing; show what will be committed.

## Implementation notes

- **Files.** `workout/workout.ts`, `.html` and `.css`, building on 02. The workout ID still works as in 02: it is made when the Targets load, kept through every failed save and cleared only when a save succeeds. `entries` is still the `linkedSignal` over the Targets, holding the raw typed text. Each entry gained `skipped`.
- **Errors.** One `errors` signal holds every error the page shows, client or server, as `{ exerciseId | null, setNumber | null, message }`. The template shows each error in one of three places:
  - under its set row (each set has its own `<tbody>` with the input row and an error row; both inputs point at the error with `aria-describedby` and `aria-invalid`);
  - under its exercise;
  - above the form.

  Every error list has `role="alert"`. A failed save goes through 01's `toPageError` unchanged and is then placed:
  - the exercise is the one at the item's `exerciseIndex` in the request as sent (the IDs and set counts are recorded at submit, skipped exercises left out); without an index, it is the one with the item's `exerciseId`;
  - an exercise not on the form, or an index out of range, goes above the form; a set number with no sent row goes under its exercise; no error is dropped;
  - a lone message (a 400 `detail`, a 409 `detail`, „Nepavyko susisiekti su serveriu…“ for a network error or any other status) goes above the form.

  API texts are shown as received.
- **The workout endpoint sends no exercise index today.** `POST /workouts` sends only the engine's `{exerciseId, setNumber, message}` items and single `detail` texts; only program creation's `RequestError` carries `exerciseIndex`. The mapping is built as the spec asks and tested with a made-up 400 (author, 2026-12-06).
- **Client checks** run on submit, only for exercises that are not skipped. If any check fails, the errors show and nothing is sent; this replaces 02's stopgap of sending `null`:
  - every exercise skipped: „Pažymėkite bent vieną pratimą“ above the form;
  - a weight `parseWeight` rejects, empty included: „Įveskite svorį skaičiumi“;
  - reps that are not a whole number (`^-?\d+$` after trimming; „8,5“, „abc“, empty): „Įveskite pakartojimų skaičių“ (author, 2026-12-06).

  A row can show both texts. Negative and zero reps, and any number for the weight (1000, −5, 60,3), are sent unchanged for the server's rule 1 texts.
- **Rows and skipping.**
  - „Pašalinti seriją“ removes the last row, down to one. „Pridėti seriją“ adds a fresh row (the Target, empty reps) up to the planned count. Both are always shown and disabled at their limit.
  - „Praleisti pratimą“ (a checkbox) hides the rows and row buttons; the name, plan, Target and Record stay (author, 2026-12-06). Unticking brings the rows back as typed.
  - An error goes with what it belongs to: removing a row drops that row's errors, skipping drops all of the exercise's errors.
  - While a save runs, every input, the row buttons and the checkbox are disabled (each bound directly: a disabled `<fieldset>` does not set an input's own `disabled` property), so the form still matches the request when its errors come back.
- **When errors clear:** every submit clears them before the client checks, and so does every Targets load. Typing does not.
- **Result with a skipped exercise:** no code change. The page lists the response's exercises, which are only the logged ones; one test pins it.
- **New UI texts (author-approved):** „Pašalinti seriją“, „Pridėti seriją“.
- **Tests (31 new, approved 2026-12-06)** in `workout/workout-errors.spec.ts`. One of them, „clears the old errors when the workout is submitted again“, was already green in the red run, since no errors were shown then; it guards the clearing now. Additions only:
  - `src/testing/workout-fixtures.ts`: the API's rejection texts, `errorsProblem(errors)`, `detailProblem(status, detail)`;
  - `src/testing/workout-page.ts`: `typeReps`, `exerciseBlock`, `rowErrors` (through the weight field's `aria-describedby`), `exerciseErrors`, `formErrors`, `rowCount`, `exerciseButton` / `clickInExercise`, `skipBox` / `toggleSkip`.

  The 75 earlier tests are unchanged except for the clock fix below.
- **Clock fix in three slice 01 tests (author-approved, its own commit):** the two expired-token tests in `auth/session.spec.ts` and the wrong-password test in `login/login-notice.spec.ts` signed in with a token expiring at `2026-12-06T18:00:00Z` before faking the clock, so they failed once the real clock passed that time (on `main` too). Each now fakes `Date` at 17:00Z before `signInAs` and moves it to 18:00:01Z as before; nothing else changed. No other test depends on the real clock: every other sign-in uses `FUTURE` (2099), and the only other fixed time (`workout.spec.ts`, the local-date test) fakes the clock first.
- **Review fixes (author, 2026-12-06).** One `logged` computed (the exercises not skipped) feeds both the client checks and the request, so what is checked is what is sent. `canRemove(entry)` and `canAdd(entry)` hold the row limits for both the buttons' `[disabled]` and the `removeRow`/`addRow` guards. The exercise loop's `@let errors` is now `exerciseProblems`, so it no longer hides the `errors` signal. No test changed.
- **Known limits (author, 2026-12-06), not fixed in the prototype:**
  - Every error list has its own `role="alert"`, so after a 400 with several errors a screen reader reads several alerts back to back; „Praleisti pratimą“, „Pašalinti seriją“ and „Pridėti seriją“ repeat per exercise without the exercise name. One shared alert above the form would fix it, but would change the approved helpers `exerciseErrors` and `formErrors`, which find errors by `role="alert"`.
  - Reps too large for the API's `int` (e.g. `99999999999`) pass the client check (`parseReps` only asks for a whole number). The API then likely rejects the request before any rule runs with a 400 without `detail`, which the page shows as „Nepavyko susisiekti su serveriu…“, so the client is asked to retry something that cannot succeed. Not checked against the API.
- **Checks.** `npm test` 107/107, `npm run build` without warnings; `dotnet build` 0 warnings; engine 173/173, API 324/324 (no backend change).
