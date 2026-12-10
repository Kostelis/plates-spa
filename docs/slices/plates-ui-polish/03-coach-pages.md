# 03: Coach pages: client list, programs, assignment

**What to build:** the coach's pages match the client's: the client list as row cards with the Stuck count as an amber badge above zero; the program list as row cards; the program form with each exercise row as a card and move and remove as small raised buttons; the assignment page with the programs as selectable row cards, the selected one with `--accent-tint` and a violet border, and „Priskirti“ as the violet primary button. Spec: `docs/specs/2026-12-09-plates-ui-polish.md`, "Slices" 3; prototype patterns: the leaderboard row for lists, „Privatumo nustatymai“ options for the radio list.

**Blocked by:** 01 (Tokens, base and shell).

**Status:** done

**Branch:** before any change, create `ui-polish-coach-pages` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No npm or NuGet package.
- [x] Uses only the shared classes from 01 (`.card`, `.row-card` and its selectable and selected state, `.tile`, `.badge`, `.pill`) and the tokens; defines no new shared pattern and no raw colour. Page-specific layout lives in each page's own stylesheet.
- [x] Client list (see Deviations: rows are the base table row cards): each client a row card; Stuck count as the warning badge when above zero, plain muted text at zero; „Keisti programą“ and the client's decisions link readable; „Pakviesti klientą“ and its link box in the 01 look.
- [x] Program list (see Deviations: „Nauja programa“ is a link): each program a row card (name, exercise count, created date, „Redaguoti“); „Nauja programa“ the primary button; the empty „Programų dar nėra“ as a notice.
- [x] Program form: each exercise row a card with its fields in the inset style; move and remove as small secondary buttons; the row's 400 errors stay under that row; the edit page's note readable.
- [x] Assignment page: each radio option a selectable row card (the whole card clickable through its label, focus visible); the checked one in the selected state; the reset warning as a notice; „Priskirti“ primary, disabled state visible.
- [x] Markup stays: labels, roles, headings and texts unchanged; only classes (and at most a wrapper) added. All client specs pass unchanged; a needed change to an approved test stops the slice for the author's consent.
- [x] `npx ng test --watch=false` and `npx ng build` in `client/`.
- [x] Manual: no browser check in this slice; the four pages (including a form with a 400 error on a row and an assignment change) are covered by the author's single walkthrough in slice 04 (roadmap decision log, 2026-12-10).
- [x] Update the roadmap row; summarize and ask the author before committing; show what will be committed.

## Implementation notes

- No package. Templates gain classes only, plus one wrapper (`<span>` around the Stuck count); no text, label, role or heading changed.
- Client list (`client-list.css`): the table full width, rows the base row cards with a raised hover; the Stuck count a `.badge .badge-warning` above zero, `.muted` at zero; the cell keeps `.attention` (the specs' `isHighlighted` reads it). „Pakviesti klientą“ the primary button; its link box a `.card`.
- Invitation link box (`shared/invitation-link.ts`): the box gets the shared `.card` class and drops its own border and padding. The component is shared, so the Gym and administrator pages (slice 04) get the same box.
- Program list (`program-list.css`): rows as on the client list, the name bold, the exercise count and created date muted with tabular numbers; „Nauja programa“ looks like the primary button; „Programų dar nėra“ already `.notice`.
- Program form (`program-form.css`): each `fieldset.program-exercise` a `.card`, its legend floated inside the card as its heading (not on the border); field labels small and muted, inputs and selects the base inset style; „Aukštyn“, „Žemyn“, „Pašalinti“ small `.secondary`; row errors stay inside their card above the fields; the edit page's note the base `.notice`.
- Assignment page (`program-assignment.css`): the fieldset loses its border, its options a column of `.row-card.selectable` labels (the whole card clicks its radio, the focus ring on the card, the checked one selected through the shared `:has(input:checked)`); the reset warning a `.notice`; „Priskirti“ the base primary and disabled button.
- `npx ng build` green; `npx ng test --watch=false`: 20 files, 292 specs passed, none changed.
- Pre-commit check (/code-review medium): no findings.
- Review fixes after /review-changes (author's choices): the row hover on the client and program lists dropped (the rows themselves do not click); the Stuck rule written once (`@let stuck` in the row, used by `.attention` and the badge); the program list cells selected by class (`name`, `count`, `created`), not by position; `program-form.css` sets each actions row's gap once and the small row buttons at 0.9rem as on the workout page. „Nauja programa“ keeps its page rule (Deviations), the assignment page's empty-state link stays plain, and the link box inside a card goes to slice 04.

## Deviations

- List rows are not `.row-card` elements. The client and program lists stay tables (spec: "tables stay tables"); `.row-card`'s padding and border do not apply to a `<tr>`, so each row is the slice 01 base table row (rounded `--surface` cells), the same look.
- „Nauja programa“ is a link to a page, not a button, and slice 01 has no shared button-look class for links. Its primary look is a page rule in `program-list.css` with the button's tokens; changing it to a `<button>` would change the markup and behaviour.
