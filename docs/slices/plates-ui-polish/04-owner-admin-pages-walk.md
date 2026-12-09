# 04: Owner and administrator pages, full-journey walk

**What to build:** the owner's Gym page shows the Plan and usage as stat tiles, the coach and client invitation forms in cards and the pending invitations as row cards; the administrator's Gym list shows each Gym as a row card with its Plan select and usage, and the new Gym's owner link in the 01 link box. The slice, and step 8, ends with the README's "Presenting the full journey" walked once in the new look. Spec: `docs/specs/2026-12-09-plates-ui-polish.md`, "Slices" 4 and "Testing Decisions" (Manual).

**Blocked by:** 01 (Tokens, base and shell) for the pages; the closing walk also needs 02 (Client workout page and coach decisions page) and 03 (Coach pages) to be done.

**Status:** todo

**Branch:** before any change, create `ui-polish-owner-admin` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No npm or NuGet package.
- [ ] Uses only the shared classes from 01 (`.card`, `.row-card`, `.tile`, `.badge`, `.pill`) and the tokens; defines no new shared pattern and no raw colour. Page-specific layout lives in each page's own stylesheet.
- [ ] Gym page: the Plan and the usage counts as `.tile`s, keeping today's texts („Planas: …“, „Klientai: …, laukiantys kvietimai: …, iš viso … iš …“; a tile may wrap a text, not split it into new texts); „Pakviesti trenerį“ and „Pakviesti klientą“ forms in cards, the „Treneris“ select inset; the pending list as row cards with „Atšaukti“ as a small danger or secondary button; the link box with „Kopijuoti“.
- [ ] Administrator Gym list: each Gym a row card (name, Plan select, usage); „Nauja sporto salė“ form in a card; the owner's link box; a failed Plan change's message readable next to the restored select.
- [ ] Markup stays: labels, roles, headings and texts unchanged; only classes (and at most a wrapper) added. All client specs pass unchanged; a needed change to an approved test stops the slice for the author's consent.
- [ ] `npx ng test --watch=false` and `npx ng build` in `client/`.
- [ ] Manual: both pages checked on `ng serve` against the screenshots at desktop width only (see the roadmap's 2026-12-09 decision log entry); then, with 02 and 03 merged, the README's full journey walked once in the browser in the new look (no README text change). The author's walk recorded in the notes; a bug found stops the slice for the author before any fix.
- [ ] Roadmap: step 8 row done, decision log entry; `CLAUDE.md` "Now:" (ask the author before changing it). Summarize and ask the author before committing; show what will be committed.
