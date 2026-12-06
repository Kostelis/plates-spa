# 04: Coach's client list and a client's decisions

**What to build:** a signed-in coach sees their own clients with each one's active program and Stuck count, opens a client, and reads every saved workout's decisions with reasons, newest first. This is the coach's side of section 7 in the browser. Spec: `docs/specs/2026-12-06-plates-client.md`, "Pages".

**Blocked by:** 01 (Skeleton, generated client, login and role routing). Independent of 02–03.

**Status:** done on branch `client-coach-pages` (not merged)

**Branch:** before any change, create `client-coach-pages` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Tests first, shown to the author and approved before implementation, through the one seam, with the section 7 fixtures:
  - the list sends `GET /api/clients` and shows each client's name, program name or „Programa nepriskirta“, and the Stuck count under „Įstrigę pratimai“; a count above zero is highlighted, zero is not;
  - an empty list shows „Klientų dar nėra“;
  - a client's name links to `/clients/{clientId}`;
  - the decisions page sends `GET /api/clients/{id}/decisions` and `GET /api/clients`, and shows the client's name;
  - workouts in the API's order (newest first), each with its date and, per exercise, name, new Target, decision label, the API's reason, „Nesėkmių iš eilės: {n}“ and Record: the section 7 later workout (squat 65 kg DIDINTI, Record 76,0; bench press 42,5 kg MAŽINTI) above the earlier one (squat 60 kg IŠLAIKYTI, Record 74,0; bench press 47,5 kg NESĖKMĖ, „Nesėkmių iš eilės: 1“, Record 58,6);
  - a Limit row is highlighted;
  - no workouts shows „Treniruočių dar nėra“;
  - a 404 shows the API's `detail` („Klientas nerastas“) and no history;
  - „← Visi klientai“ returns to the list.
- [x] The decision labels and weights use 01's label map and weight helper; the 404 uses 01's error function.
- [x] No backend change. `npm test` and `npm run build` pass in `client/`; `dotnet build` and `dotnet test` still pass; earlier client tests unchanged.
- [x] Summarize the changes and ask the author before committing; show what will be committed.

## Implementation notes

- **Files.** `clients/client-list.ts`, `.html`, `.css` replace the placeholder; the `/clients` route is unchanged. New `clients/client-decisions.ts`, `.html`, `.css` on `/clients/:clientId` with `roleGuard('coach')` and `runGuardsAndResolvers: 'always'`, title „Kliento sprendimai · Plates“.
- **Client list.** State: `clients` (null while loading) and `loadError`. „Kraunama…“ while loading; a failed load shows `toPageError(e).message`, as the workout page does. A table „Klientas“, „Programa“, „Įstrigę pratimai“; each name is a `routerLink` to `/clients/{clientId}`; a missing program shows „Programa nepriskirta“. A Stuck count above zero gets the class `attention` (bold, amber background); zero gets none.
- **Decisions page.** One `page` signal: `loading`, `error` (message) or `ready` (name, workouts). `GET /clients/{id}/decisions` and `GET /clients` run at once (`forkJoin`). Each request catches its own error, so the page decides only after both have answered, whatever order they answer in. The decisions' error wins (a 404 shows the API's „Klientas nerastas“); then the list's error; otherwise the history. Any error shows no name and no history. „← Visi klientai“ is always shown, also while loading and on an error.
- **History.** `<h1>` is the client's name. Then one `<section>` per workout in the API's order (newest first), with an `<h2>` date. One `<article>` per exercise, as in 02's result view: `<h3>` name, „Kitas tikslas: {kg}“, the label (01's `decisionLabel`) and the API's reason, „Nesėkmių iš eilės: {n}“, „Rekordas: {kg}“ (01's `formatRecord`) or „Rekordo dar nėra“. A Limit exercise gets the class `attention` on its `<article>` (Limit-coloured border and background). No workouts: „Treniruočių dar nėra“.
- **Date.** `formatDate(date, 'longDate', 'lt')` inside `<time datetime="yyyy-MM-dd">`, printing „2026 m. gruodžio 6 d.“. Angular reads a `yyyy-MM-dd` string as a local date, so it does not shift by a day behind UTC (tested in America/New_York).
- **`clientId` from the route snapshot.** It is read once when the component is created. No link goes from one client to another, so each client opened gets a new component. A same-URL navigation runs the guard again (expiry still ends the session) but does not fetch again (author, 2026-12-06).
- **Shared decision colours (author, 2026-12-06).** `styles.css` `:root` gained `--neutral-bg`, `--increase-bg`, `--limit-bg`, `--warning-bg` and `--success`. The `.code` / `.code-*` badge moved from `workout.css` to `styles.css`, so the workout result and the decisions page share it. `workout.css` (`.new-record`) and `.notice` use the variables, with the same values as before; no visual change, no markup change.
- **New UI texts (author-approved):** the table headers „Klientas“ and „Programa“, the page title „Kliento sprendimai · Plates“. Reused from 02: „Kitas tikslas: {kg}“, „Rekordas: …“, „Rekordo dar nėra“, „Kraunama…“.
- **Tests (24 new, approved 2026-12-06):** 8 in `clients/client-list.spec.ts`, 16 in `clients/client-decisions.spec.ts`.
  - The highlight hook is the class `attention` (author).
  - The error `it.each` answers the list first in every case. Its „both fail“ case (list 500, decisions 404) shows „Klientas nerastas“, which pins „the decisions' error wins“.
  - „A client opening /clients/{id}“ was already green in the red run, since an unknown route fell through to the client's start page. It now checks `roleGuard('coach')`.
  - New files only: `src/testing/coach-fixtures.ts` (the two clients, the section 7 later and earlier workouts, a Limit workout, the 404 and 500 bodies) and `src/testing/coach-pages.ts` (`openClientList`, `openDecisions`, `link`/`clickLink`, `clientRow`/`clientRowText`, `stuckCell`, `workoutSections`, `outcomeBlock`/`outcomeText`, `isHighlighted`, `decisionsUrl`). The New York test reuses `useTimeZone` from `workout-page.ts`.
  - The 107 earlier tests and their helpers are unchanged. No earlier test calls `verify()` after a coach lands on `/clients`, so the list's new request broke none.
- **Known limits (author, 2026-12-06), no code:**
  - If the decisions load but `GET /clients` lacks the client (a race, e.g. the client is reassigned in between), the history shows without the name heading. Untested.
  - A non-GUID id (`/clients/abc`) does not match the API's `{clientId:guid}` route, so the API answers a bare 404 without `detail`. The page then shows „Nepavyko susisiekti su serveriu…“. Reachable only by typing a URL.
- **Checks.** `npm test` 131/131, `npm run build` without warnings; `dotnet build` 0 warnings; engine 173/173, API 324/324 (no backend change). `ng serve` against `docker compose up` serves `/clients/{id}`, and `/api/clients` without a token answers 401 through the proxy. The signed-in pages were checked by the tests only; the author does the manual check as treneris@plates.example.
