# 06: Administrator pages: Gyms and Plan change

**What to build:** the platform administrator sees every Gym with its Plan and client count, creates a Gym (optionally with the owner also a coach) and copies the owner's link, and changes a Gym's Plan. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Administrator).

**Blocked by:** 04.

**Status:** not started

**Branch:** before any change, create `step7-client-admin` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No new npm package.
- [ ] Tests first, shown to the author and approved before implementation:
  - `GET /api/admin/gyms`: a row per Gym with name, Plan and „{count} iš {limit}“ (unlimited: „{count}, neribota“);
  - changing a row's Plan sends `PUT /api/admin/gyms/{id}/plan` with the Plan name and updates the row from the response; a 404 or 400 shows the API's message and restores the select;
  - „Nauja sporto salė“ sends `POST /api/admin/gyms` with name and `alsoCoach`; the new row appears and the owner's link is shown with „Kopijuoti“ (clipboard call checked);
  - an empty name is caught before sending; the server's field error shows under the name;
  - a coach or client opening `/admin/gyms` lands on their start page.
- [ ] New UI texts listed for the author's approval.
- [ ] `npm test`, `npm run build`; `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask before committing.

## Implementation notes

(Filled in while the slice is built.)
