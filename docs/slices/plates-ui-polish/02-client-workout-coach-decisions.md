# 02: Client workout page and coach decisions page

**What to build:** the client's workout page looks like the prototype's active workout: each exercise is a card, each planned set a row with its set number, Target and the inset weight and reps fields in columns (the page's existing labels, no new column headings); a removed set or a skipped exercise is visibly dimmed. After saving, each exercise shows its decision as a coloured badge, the reason, the next Target and the Record, with the gold „Naujas rekordas!“ badge. The coach's client decisions page shows one card per workout with the same decision rows. Spec: `docs/specs/2026-12-09-plates-ui-polish.md`, "Slices" 2; prototype screens „Aktyvi treniruotė“, „serija patvirtinta“ and „Treniruotės detalės“ in `docs/design/figma/`.

**Blocked by:** 01 (Tokens, base and shell).

**Status:** done

**Branch:** before any change, create `ui-polish-client-pages` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No npm or NuGet package.
- [x] Uses only the shared classes from 01 (`.card`, `.row-card`, `.tile`, `.badge`, `.pill`) and the tokens; defines no new shared pattern and no raw colour. Page-specific layout (the set row's columns, the dimmed state) lives in the page's own stylesheet.
- [x] Workout page (see Deviations: no Target column, no removed-set row): exercise cards; set rows in columns (set number, Target, weight, reps); inset fields; a removed set and a skipped exercise dimmed but still readable (AA contrast on the dimmed text); the add/remove set controls as small secondary buttons.
- [x] Save result: per exercise the decision badge, the reason, the next Target and the Record; the „Naujas rekordas!“ badge in the record variant; validation errors under the set or exercise they belong to stay where they are and readable.
- [x] Decision labels: in `workout.html` and `client-decisions.html` switch `code code-{{…}}` to `badge badge-{{…}}`, then remove the `.code` / `.code-*` aliases from `styles.css` (no spec references `.code`).
- [x] Client decisions page: one `.card` per workout (date as the card heading), decision rows laid out as on the workout result, the same badges.
- [x] Markup stays: labels, roles, headings and texts unchanged; only classes (and at most a wrapper) added. All client specs pass unchanged; a needed change to an approved test stops the slice for the author's consent.
- [x] `npx ng test --watch=false` and `npx ng build` in `client/`.
- [x] Manual: moved to slice 04's walk (see Deviations). Was: both pages checked on `ng serve` against the screenshots at desktop width only (see the roadmap's 2026-12-09 decision log entry), with the section 7 demo (Targets, one save with Increase, Deload and a new Record, one save with a validation error); the author's check recorded in the notes.
- [x] Update the roadmap row; summarize and ask the author before committing; show what will be committed.

## Implementation notes

- No package. Templates gain classes only, plus one class binding (`[class.skipped]` on the exercise card); no wrapper, no text, label, role or heading changed. `workout.html`: form exercises `.card`, result exercises `.outcome .card`, the decision `badge badge-{code}`, „Naujas rekordas!“ also `.badge .badge-record`, „Pašalinti seriją“ / „Pridėti seriją“ `.secondary`, the Failure and Record lines `.failures` / `.outcome-record`. `client-decisions.html`: each workout `<section>` a `.card` with the date heading, each exercise `.outcome`, the same badges.
- `.code` / `.code-*` aliases removed from `styles.css` (and its comment); no template uses them now.
- Workout form (`workout.css`): exercise cards; the set rows raised (`--surface-raised`) inside the card, the row being typed in on `--accent-tint` (`:focus-within`), the set number column as narrow as „1 serija“, inputs inset with tabular numbers; a set's errors stay under its row on the card; the add/remove buttons small secondary. A skipped exercise: card on `--bg` with a dashed border, heading and Target muted (`--muted` on `--bg` 7.5:1, AA).
- Save result and decisions rows share one layout (`.outcome`, a two-column grid, copied in each page stylesheet): name with the next Target on the right, then the badge and reason across, then the Failure counter (muted) and the Record on the right with the gold badge. On the decisions page the rows are bordered, not raised, so the neutral IŠLAIKYTI badge (`--surface-raised`) still stands out; the Limit row keeps its pink border and tint.
- The duplicated `.outcome` / `.failures` / `.outcome-record` rules in `workout.css` and `client-decisions.css` are accepted (author's review, 2026-12-10): the shared classes are closed after slice 01 (spec).
- `npx ng build` green; `npx ng test --watch=false`: 20 files, 292 specs passed, none changed.
- Pre-commit check (/code-review medium): no findings.

## Deviations

- No Target column in the set rows. The Target stays once per exercise („Tikslas: …“ under the heading): a Target cell in every row would add text the page does not have and a column with no heading, against "texts unchanged, only classes (and at most a wrapper)". Rows are set number, weight, reps.
- No browser check here, covered by slice 04's walk (author's decision 2026-12-10: slices 02–04 are built first, then the author walks the whole client once and lists adjustments for one follow-up commit).
- No dimmed removed set: „Pašalinti seriją“ drops the last row from the form (no row is kept in a removed state), so there is nothing to dim without a behaviour change. Only the skipped exercise is dimmed.
