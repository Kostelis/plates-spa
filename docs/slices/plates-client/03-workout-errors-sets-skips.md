# 03: Workout errors, fewer sets and skipped exercises

**What to build:** when the server rejects a workout, the client sees every rule 1 error at the set or exercise it belongs to, keeps what they typed, and can submit again. The section 7 rejection of a 1000 kg set works in the browser. The client can also log fewer sets than planned and skip an exercise. Spec: `docs/specs/2026-12-06-plates-client.md`, "Pages" (workout page).

**Blocked by:** 02 (Client's workout page).

**Status:** todo

**Branch:** before any change, create `client-workout-errors` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation, through the one seam:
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
- [ ] Error placement uses 01's error function; the API's texts are shown as received.
- [ ] No backend change. `npm test` and `npm run build` pass in `client/`; `dotnet build` and `dotnet test` still pass; earlier client tests unchanged.
- [ ] Summarize the changes and ask the author before committing; show what will be committed.
