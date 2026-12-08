# 11: Full-journey walkthrough and step 7 close-out

**What to build:** the README walks the whole design-document scope in the browser on `docker compose up --build`: the administrator creates a Gym, the owner accepts and invites a coach and a client, the coach creates and assigns a program and later edits it, the client logs a workout, and a client invitation past the Plan limit is refused until the administrator raises the Plan. The section 7 demo on the seeded Gym stays as it is. Docs close step 7. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Testing Decisions" (Manual).

**Blocked by:** 01–10.

**Status:** not started

**Branch:** before any change, create `step7-walkthrough` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No code change expected; if the walkthrough finds a bug, stop and tell the author before fixing it.
- [ ] README: "Presenting the full journey" with the steps above, the administrator's credentials from `PLATFORM_ADMIN_EMAIL` / `PLATFORM_ADMIN_PASSWORD` in `.env`, links copied by hand (no emails), side-by-side tabs per role (sessionStorage).
- [ ] Walk it once on the real stack from a fresh volume (`docker compose down -v`) and record the result in the notes; the section 7 walkthrough still works.
- [ ] Roadmap: step 7 row done, decision log entry, the "Deferred" list trimmed to what stays deferred; `CLAUDE.md` "Now:" (ask the author before changing it); the client spec's Out of Scope points to step 7.
- [ ] `dotnet build`, `dotnet test`; `npm test`, `npm run build`. Summarize and ask before committing.

## Implementation notes

(Filled in while the slice is built.)
