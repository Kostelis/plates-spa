# 11: Full-journey walkthrough and step 7 close-out

**What to build:** the README walks the whole design-document scope in the browser on `docker compose up --build`: the administrator creates a Gym, the owner accepts and invites a coach and a client, the coach creates and assigns a program and later edits it, the client logs a workout, and a client invitation past the Plan limit is refused until the administrator raises the Plan. The section 7 demo on the seeded Gym stays as it is. Docs close step 7. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Testing Decisions" (Manual).

**Blocked by:** 01–10.

**Status:** done

**Branch:** before any change, create `step7-walkthrough` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No code change expected; if the walkthrough finds a bug, stop and tell the author before fixing it.
- [x] README: "Presenting the full journey" with the steps above, the administrator's credentials from `PLATFORM_ADMIN_EMAIL` / `PLATFORM_ADMIN_PASSWORD` in `.env`, links copied by hand (no emails), side-by-side tabs per role (sessionStorage).
- [x] Walk it once on the real stack from a fresh volume (`docker compose down -v`) and record the result in the notes; the section 7 walkthrough still works.
- [x] Roadmap: step 7 row done, decision log entry, the "Deferred" list trimmed to what stays deferred; `CLAUDE.md` "Now:" (ask the author before changing it); the client spec's Out of Scope points to step 7.
- [x] `dotnet build`, `dotnet test`; `npm test`, `npm run build`. Summarize and ask before committing.

## Implementation notes

- Walked 2026-12-09 on `docker compose up --build` from a fresh volume (`docker compose down -v`), administrator from `PLATFORM_ADMIN_EMAIL` / `PLATFORM_ADMIN_PASSWORD` (passed in the shell for the run; the author's `.env` has none yet). The session had no browser tool, so every README step was sent through the client's nginx (`http://localhost:4200/api`) as the pages send it, and each page route answered 200 with the app shell. Results: Gym created on „Iki 5 klientų“ (201, owner link); owner, coach and client accepted their links (200); `GET /coaches` listed the coach; program created (201) and assigned (204); Target 60 kg → workout 60 × 8, 8, 8 → 65 kg Increase, Record 76,0; the edit added bench press (200): squat kept 65 kg / 76,0, bench press 40 kg; four more client invitations → „5 iš 5“ (1 user + 4 pending); the next one 400 „Pasiekta plano klientų riba (5). Norėdami pakviesti daugiau klientų, pakeiskite planą.“; Plan → „Iki 30 klientų“ (200, limit 30); the retry 201.
- Section 7 on the seeded Gym, same run: Targets 60 kg / 47,5 kg (Records 74,0 / 58,6); workout → squat 65 kg Increase, Record 76,0, bench press 42,5 kg Deload; coach list Mantas Klientas, Stuck 1, two workouts in the decisions; a 1000 kg set → 400 „2-osios serijos svoris 1000 kg viršija 500 kg ribą“ on set 2, Targets unchanged.
- No bug found, no code change. The author still has to click the README steps once in a real browser before presenting.
- Browser walk 2026-12-09 (the author, `ng serve` against the Compose API): all nine README steps as written.

## Deviations

- The walkthrough on the real stack ran over HTTP through nginx's `/api`, not by clicking in a browser: this session had no browser tool. Every step's request and answer matched the README; the author clicks through once in the browser before presenting.
