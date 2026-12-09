# Plates: step 8 spec (UI polish after the mobile prototype)

Source of truth for behaviour: the design document (`Plates_projektavimo_dokumentas.md`) and the merged client (`docs/specs/2026-12-06-plates-client.md`, `docs/specs/2026-12-08-plates-step7.md`). This spec changes only how the client looks. The visual source is the author's mobile prototype in Figma ("Plates – prototipas", made for another course), saved as screenshots in `docs/design/figma/` so no slice needs a Figma call. Vocabulary: `GLOSSARY.md`. Status: approved by the author 2026-12-09.

## Problem Statement

The client works, but it looks like a plain HTML form: light theme, blue default buttons, bare tables, no hierarchy between a page's main action and its details. The author has a finished visual language from the mobile prototype (dark theme, violet accent, cards, pill tabs, stat tiles, coloured set rows) and wants the web client to look like it, without changing what any page does.

## Solution

Restyle the client in four slices, in plain CSS as decided in step 6 (no UI kit, no package):

- **Design tokens** as CSS custom properties in `client/src/styles.css`, taken from the prototype (below). Every component stylesheet uses the tokens, never a raw colour.
- **Shared look** for buttons, inputs, selects, cards, tables, notices, errors, badges and the header.
- **Page by page** adaptation where the prototype has a matching pattern (workout set rows, stat tiles, row cards).

Desktop first: the pages keep a centred column (wider for lists), and stay usable on a narrow window, but there is no mobile layout, no bottom navigation and no responsive rework (author's decision 2026-12-09: the prototype was for a different course).

## User Stories

1. As anyone signed in, I see a dark page with the Plates header, my role's pages as pill links (the current one filled violet) and my name and Gym, so the app looks like one product.
2. As a client, my workout page shows each exercise as a card; each planned set is a row with its Target, a weight and a reps field in the inset style, so logging looks like the prototype's active workout.
3. As a client, after saving I see each exercise's decision as a coloured badge, the reason, the next Target and the Record, with a gold „Naujas rekordas!“ badge, so the result reads at a glance.
4. As a coach, my client list, a client's decisions, the program list, the program form and the assignment page use row cards, stat-tile style counts and the violet primary button, so my pages match the client's.
5. As an owner or administrator, the Gym page, invitations and the Gym list use the same cards, tables and buttons.
6. As anyone, error messages, notices, disabled buttons and keyboard focus stay clearly visible on the dark background.

## Implementation Decisions

### Tokens (from the prototype, sampled from `docs/design/figma/prototype-page.png`)

| Token | Value | Use in the prototype |
|---|---|---|
| `--bg` | `#0E0E13` | screen background |
| `--surface` | `#18181F` | cards, list rows |
| `--surface-raised` | `#23232D` | stat tiles, secondary buttons, chips |
| `--inset` | `#08080D` | input fields inside a row |
| `--border` | `#2E2E3A` | card and field borders |
| `--fg` | `#F5F5F7` | text |
| `--muted` | `#A1A1AA` | secondary text, column labels |
| `--accent` | `#7C3AED` | primary button, current pill, focused row border |
| `--accent-fg` | `#A78BFA` | links, the current pill's text on a tint |
| `--accent-tint` | `#2A1F45` | selected row and segment background |
| `--success` / `--success-tint` | `#22C55E` / `#13291D` | a done set, DIDINTI |
| `--record` / `--record-tint` | `#F5C542` / `#3A3115` | records, „Naujas rekordas!“, the PR badge |
| `--danger` / `--danger-tint` | `#F472B6` / `#2B1424` | errors, RIBA (prototype's pink) |
| `--danger-fill` | `#BE185D` | filled danger button (darkened from the sampled `#DB2777` for AA text contrast, author's decision in slice 01) |
| `--warning` / `--warning-tint` | `#F59E0B` / `#33240A` | NESĖKMĖ, MAŽINTI, a Stuck count above zero (not in the prototype; amber chosen to keep step 6's meaning, distinct from the record gold) |

- Radius: 16 px cards, 12 px rows and tiles, 10 px inputs, pills fully rounded. Spacing on a 4 px scale.
- **Font:** a system font stack with Inter first (`Inter, system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif`): Inter shows where it is installed, nothing is downloaded, no package (author's decision 2026-12-09). Headings 700, numbers in tiles 700 with `font-variant-numeric: tabular-nums`.
- The decision colour meaning stays as in step 6: Increase green, Hold neutral, Failure and Deload amber, Limit red/pink; only the shades change.

### Rules for every slice

- **Markup stays.** Tables stay tables, forms stay forms, labels, roles, headings and texts are unchanged; class names may be added. The client specs find elements by role and text, so they keep passing. A slice that needs a structural change (a wrapper element, a new class) may make it; one that would change an approved test's expectations stops for the author's consent.
- **No behaviour change**, no new texts, no backend change, no new route.
- **Contrast:** text on `--bg` and `--surface` meets WCAG AA (4.5:1; `--muted` on `--surface` is about 7:1). Focus is a visible 2 px `--accent-fg` outline on every interactive element.
- **Not copied from the prototype:** feed, comments, likes, leaderboards and DOTS, friends, notifications, rest timer, workout duration and volume, the status bar and bottom navigation, the "Baigti" flow. Section 2 of the design document excludes leaderboards and notifications; the rest has no Plates feature.
- Each component keeps its own stylesheet; shared patterns (card, row card with its selectable state, tile, badge, pill) are global classes in `styles.css`, named once and all defined in slice 1; slices 2–4 only use them and never invent their own (author's condition, 2026-12-09).

### Slices (`docs/slices/plates-ui-polish/01`–`04`)

1. **Tokens, base and shell:** the tokens, body and typography, buttons (primary violet, secondary raised, danger pink), inputs and selects (inset), cards, tables as row cards (`border-spacing`, rounded rows), notices, field and form errors, the decision `.code` badges, the header with pill links and the sign-out button, the login and accept-invitation pages. It defines every shared pattern as a global class in `styles.css`: `.card`, `.row-card` and its selectable and selected state, `.tile`, `.badge` (with the decision, record and warning variants), `.pill` (with the current state). After this slice every page is dark and readable. Blocked by: none.
2. **Client pages:** the workout page (exercise cards; set rows laid out as the prototype's (set number, Target, weight and reps fields in columns, using the page's existing labels, no new column headings); inset fields; a removed set or skipped exercise visibly dimmed; the save result with badges, reasons, next Targets and Records, the gold new-record badge) and the coach's client decisions page (one card per workout, decision rows as on the workout result). Blocked by: 1.
3. **Coach pages:** client list (row cards, Stuck count as an amber badge above zero), program list and program form (exercise rows as cards, move and remove as small raised buttons), assignment page (radio options as selectable row cards, the selected one with `--accent-tint` and a violet border). Blocked by: 1.
4. **Owner and administrator pages, full-journey walk:** Gym page (usage as stat tiles, invitation forms, pending list), administrator Gym list (Plan select, the owner link box); ends with the README's full journey walked once in the new look. Blocked by: 1; the closing walk also needs 2 and 3.

Order: 01 → 02 → 03 → 04. Slices 2–4 are independent in CSS (each touches only its own pages' stylesheets and uses the shared classes from 1); only the walk at the end of 4 needs all of them.

Estimate: about 900–1,300 CSS lines in all (today 625), small template changes (classes, at most a wrapper), no TypeScript change beyond what a class binding needs.

### Packages

- None. No npm or NuGet package; no font file. Each slice checks this again (`CLAUDE.md` rule).

## Testing Decisions

- No new unit tests for styling: the restyle has no behaviour, and the specs already cover every page by role and text. All 292 client specs stay green without changes; a needed change to an approved test stops the slice for consent.
- Before a slice is done: `npx ng test --watch=false` and `npx ng build` in `client/`.
- **Manual:** each slice is checked in the browser on `ng serve` (or `docker compose up --build`) against the screenshots in `docs/design/figma/`, at desktop width only (author's decision 2026-12-09, roadmap decision log: no narrow-window check). The slice notes record what the author saw. Slice 4 ends with the README's full journey walked once in the new look.

## Out of Scope

- A mobile layout, bottom navigation, a light/dark switch (dark only).
- New features from the prototype (listed above), icons beyond plain text or Unicode symbols, avatars with photos (an initial in a circle is allowed where a name is shown).
- Animations beyond simple hover and focus transitions.
- Backend, API and README text changes (the README walkthrough wording stays; screenshots are not added).

## Further Notes

- `docs/design/figma/`: `prototype-page.png` (all 27 prototype screens and the components section, 3680 × 4880), and crops: `components.png` (set rows, leaderboard row, workout card, bottom nav), `screens-feed-workout-leaderboard-progress.png`, `screens-workout-details-set-confirmed.png`, `screens-friends-leaderboards.png`, `screens-privacy-notifications-catalogue-added-exercise.png`. Taken from the Figma file on 2026-12-09 with one screenshot call (free-plan rate limits); the token values were sampled from the pixels, so they are close to, not guaranteed equal to, the Figma styles.
- The closest prototype patterns per page: workout page ↔ „Aktyvi treniruotė“ and „serija patvirtinta“; decisions and save result ↔ „Treniruotės detalės“ and the workout card with stat tiles; lists ↔ the leaderboard row; assignment radio list ↔ „Privatumo nustatymai“ options; header pills ↔ the exercise pills on „Lyderių lentelės“.
