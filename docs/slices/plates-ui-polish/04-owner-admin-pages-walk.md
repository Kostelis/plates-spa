# 04: Owner and administrator pages, full-journey walk

**What to build:** the owner's Gym page shows the Plan and usage as stat tiles, the coach and client invitation forms in cards and the pending invitations as row cards; the administrator's Gym list shows each Gym as a row card with its Plan select and usage, and the new Gym's owner link in the 01 link box. The slice, and step 8, ends with the README's "Presenting the full journey" walked once in the new look. Spec: `docs/specs/2026-12-09-plates-ui-polish.md`, "Slices" 4 and "Testing Decisions" (Manual).

**Blocked by:** 01 (Tokens, base and shell) for the pages; the closing walk also needs 02 (Client workout page and coach decisions page) and 03 (Coach pages) to be done.

**Status:** todo

**Branch:** before any change, create `ui-polish-owner-admin` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No npm or NuGet package.
- [ ] Uses only the shared classes from 01 (`.card`, `.row-card`, `.tile`, `.badge`, `.pill`) and the tokens; defines no new shared pattern and no raw colour. Page-specific layout lives in each page's own stylesheet.
- [ ] Gym page: the Plan and the usage counts as `.tile`s, keeping today's texts („Planas: …“, „Klientai: …, laukiantys kvietimai: …, iš viso … iš …“; a tile may wrap a text, not split it into new texts); „Pakviesti trenerį“ and „Pakviesti klientą“ forms in cards, the „Treneris“ select inset; the pending list as row cards with „Atšaukti“ as a small danger or secondary button; the link box with „Kopijuoti“.
- [ ] No card inside a same-colour card: the shared invitation link box is a `.card` since slice 03, so where this slice puts an invitation form in a card, drop the box's card look there or make the outer one not a card.
- [ ] Administrator Gym list: each Gym a row card (name, Plan select, usage); „Nauja sporto salė“ form in a card; the owner's link box; a failed Plan change's message readable next to the restored select.
- [ ] Markup stays: labels, roles, headings and texts unchanged; only classes (and at most a wrapper) added. All client specs pass unchanged; a needed change to an approved test stops the slice for the author's consent.
- [ ] `npx ng test --watch=false` and `npx ng build` in `client/`.
- [ ] Manual: the author's single walkthrough of the whole client, the only browser check of slices 02–04 (roadmap decision log, 2026-12-10): with 02 and 03 merged, on `ng serve` at desktop width only (see the roadmap's 2026-12-09 decision log entry), every page against the screenshots, following the README's full journey (no README text change). It includes slice 02's cases (the section 7 Targets, a save with Increase, Deload and a new Record, a save with a validation error, a skipped exercise, the coach's decisions page) and slice 03's (a program form with a 400 error on a row, an assignment change). The walk recorded in the notes; the author's adjustments listed under "Adjustments after the walk" and made in one follow-up commit; a bug found stops the slice for the author before any fix.
- [ ] Roadmap: step 8 row done, decision log entry; `CLAUDE.md` "Now:" (ask the author before changing it). Summarize and ask the author before committing; show what will be committed.

## Adjustments after the walk

- (The author lists them after the walkthrough; they go in one follow-up commit.)
