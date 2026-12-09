# 02: Client workout page and coach decisions page

**What to build:** the client's workout page looks like the prototype's active workout: each exercise is a card, each planned set a row with its set number, Target and the inset weight and reps fields in columns (the page's existing labels, no new column headings); a removed set or a skipped exercise is visibly dimmed. After saving, each exercise shows its decision as a coloured badge, the reason, the next Target and the Record, with the gold „Naujas rekordas!“ badge. The coach's client decisions page shows one card per workout with the same decision rows. Spec: `docs/specs/2026-12-09-plates-ui-polish.md`, "Slices" 2; prototype screens „Aktyvi treniruotė“, „serija patvirtinta“ and „Treniruotės detalės“ in `docs/design/figma/`.

**Blocked by:** 01 (Tokens, base and shell).

**Status:** todo

**Branch:** before any change, create `ui-polish-client-pages` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No npm or NuGet package.
- [ ] Uses only the shared classes from 01 (`.card`, `.row-card`, `.tile`, `.badge`, `.pill`) and the tokens; defines no new shared pattern and no raw colour. Page-specific layout (the set row's columns, the dimmed state) lives in the page's own stylesheet.
- [ ] Workout page: exercise cards; set rows in columns (set number, Target, weight, reps); inset fields; a removed set and a skipped exercise dimmed but still readable (AA contrast on the dimmed text); the add/remove set controls as small secondary buttons.
- [ ] Save result: per exercise the decision badge, the reason, the next Target and the Record; the „Naujas rekordas!“ badge in the record variant; validation errors under the set or exercise they belong to stay where they are and readable.
- [ ] Decision labels: in `workout.html` and `client-decisions.html` switch `code code-{{…}}` to `badge badge-{{…}}`, then remove the `.code` / `.code-*` aliases from `styles.css` (no spec references `.code`).
- [ ] Client decisions page: one `.card` per workout (date as the card heading), decision rows laid out as on the workout result, the same badges.
- [ ] Markup stays: labels, roles, headings and texts unchanged; only classes (and at most a wrapper) added. All client specs pass unchanged; a needed change to an approved test stops the slice for the author's consent.
- [ ] `npx ng test --watch=false` and `npx ng build` in `client/`.
- [ ] Manual: both pages checked on `ng serve` against the screenshots at desktop width only (see the roadmap's 2026-12-09 decision log entry), with the section 7 demo (Targets, one save with Increase, Deload and a new Record, one save with a validation error); the author's check recorded in the notes.
- [ ] Update the roadmap row; summarize and ask the author before committing; show what will be committed.
