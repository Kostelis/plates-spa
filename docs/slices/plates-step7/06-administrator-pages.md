# 06: Administrator pages: Gyms and Plan change

**What to build:** the platform administrator sees every Gym with its Plan and client count, creates a Gym (optionally with the owner also a coach) and copies the owner's link, and changes a Gym's Plan. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: pages" (Administrator).

**Blocked by:** 04.

**Status:** done

**Branch:** before any change, create `step7-client-admin` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No new npm package.
- [x] Tests first, shown to the author and approved before implementation:
  - `GET /api/admin/gyms`: a row per Gym with name, Plan and „{count} iš {limit}“ (unlimited: „{count}, neribota“);
  - changing a row's Plan sends `PUT /api/admin/gyms/{id}/plan` with the Plan name and updates the row from the response; a 404 or 400 shows the API's message and restores the select;
  - „Nauja sporto salė“ sends `POST /api/admin/gyms` with name and `alsoCoach`; the new row appears and the owner's link is shown with „Kopijuoti“ (clipboard call checked);
  - an empty name is caught before sending; the server's field error shows under the name;
  - a coach or client opening `/admin/gyms` lands on their start page.
- [x] New UI texts listed for the author's approval.
- [x] `npm test`, `npm run build`; `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask before committing.

## Implementation notes

- Page: `client/src/app/admin/admin-gyms.{ts,html,css}`, tests `admin-gyms.spec.ts` (13, approved 2026-12-09 with the UI texts). No package.
- Approved texts: table „Sporto salė“, „Planas“, „Klientai“; Plans „Iki 5 klientų“, „Iki 30 klientų“, „Neribotas“; „{count} iš {limit}“, „{count}, neribota“; „Sporto salių dar nėra“; „Nauja sporto salė“, „Pavadinimas“, „Savininkas taip pat treneris“, „Sukurti“; „Savininko kvietimo nuoroda“, „Kopijuoti“, „Nukopijuota“, „Nepavyko nukopijuoti. Pažymėkite nuorodą ir nukopijuokite ją.“ (a refused or missing `navigator.clipboard`; the link stays selectable text).
- Beyond the listed tests: the empty list and the clipboard refusal. The client and owner redirect tests pass without new code (slice 04's `roleGuard`); the coach case is in `navigation.spec.ts`.
- A Plan change disables that row's select while waiting; a failed change puts the select back by hand, since the row's data is unchanged and nothing re-renders it. A 400 without `detail` shows its first field message.
- The page sorts the loaded list and inserts a created Gym with `localeCompare(…, 'lt')`, so it is consistent on its own (author's fix 2026-12-09). 201 answers use a local `respondCreated` helper in the spec, not a harness change.
- **Pre-existing nit, not changed here:** `GET /admin/gyms` orders in the database (`OrderBy(g => g.Name)`, default collation), not in Lithuanian order (`LithuanianOrder`), so a reload may order Gyms differently from the page's insert.
