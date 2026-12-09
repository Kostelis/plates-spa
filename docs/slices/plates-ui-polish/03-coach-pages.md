# 03: Coach pages: client list, programs, assignment

**What to build:** the coach's pages match the client's: the client list as row cards with the Stuck count as an amber badge above zero; the program list as row cards; the program form with each exercise row as a card and move and remove as small raised buttons; the assignment page with the programs as selectable row cards, the selected one with `--accent-tint` and a violet border, and „Priskirti“ as the violet primary button. Spec: `docs/specs/2026-12-09-plates-ui-polish.md`, "Slices" 3; prototype patterns: the leaderboard row for lists, „Privatumo nustatymai“ options for the radio list.

**Blocked by:** 01 (Tokens, base and shell).

**Status:** todo

**Branch:** before any change, create `ui-polish-coach-pages` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No npm or NuGet package.
- [ ] Uses only the shared classes from 01 (`.card`, `.row-card` and its selectable and selected state, `.tile`, `.badge`, `.pill`) and the tokens; defines no new shared pattern and no raw colour. Page-specific layout lives in each page's own stylesheet.
- [ ] Client list: each client a row card; Stuck count as the warning badge when above zero, plain muted text at zero; „Keisti programą“ and the client's decisions link readable; „Pakviesti klientą“ and its link box in the 01 look.
- [ ] Program list: each program a row card (name, exercise count, created date, „Redaguoti“); „Nauja programa“ the primary button; the empty „Programų dar nėra“ as a notice.
- [ ] Program form: each exercise row a card with its fields in the inset style; move and remove as small secondary buttons; the row's 400 errors stay under that row; the edit page's note readable.
- [ ] Assignment page: each radio option a selectable row card (the whole card clickable through its label, focus visible); the checked one in the selected state; the reset warning as a notice; „Priskirti“ primary, disabled state visible.
- [ ] Markup stays: labels, roles, headings and texts unchanged; only classes (and at most a wrapper) added. All client specs pass unchanged; a needed change to an approved test stops the slice for the author's consent.
- [ ] `npx ng test --watch=false` and `npx ng build` in `client/`.
- [ ] Manual: the four pages checked on `ng serve` against the screenshots at desktop width only (see the roadmap's 2026-12-09 decision log entry), including a form with a 400 error on a row and an assignment change; the author's check recorded in the notes.
- [ ] Update the roadmap row; summarize and ask the author before committing; show what will be committed.
