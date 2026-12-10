# 04: Owner and administrator pages, full-journey walk

**What to build:** the owner's Gym page shows the Plan and usage as stat tiles, the coach and client invitation forms in cards and the pending invitations as row cards; the administrator's Gym list shows each Gym as a row card with its Plan select and usage, and the new Gym's owner link in the 01 link box. The slice, and step 8, ends with the README's "Presenting the full journey" walked once in the new look. Spec: `docs/specs/2026-12-09-plates-ui-polish.md`, "Slices" 4 and "Testing Decisions" (Manual).

**Blocked by:** 01 (Tokens, base and shell) for the pages; the closing walk also needs 02 (Client workout page and coach decisions page) and 03 (Coach pages) to be done.

**Status:** done

**Branch:** before any change, create `ui-polish-owner-admin` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No npm or NuGet package.
- [x] Uses only the shared classes from 01 (`.card`, `.row-card`, `.tile`, `.badge`, `.pill`) and the tokens; defines no new shared pattern and no raw colour. Page-specific layout lives in each page's own stylesheet.
- [x] Gym page (see Deviations: tiles keep whole texts): the Plan and the usage counts as `.tile`s, keeping today's texts („Planas: …“, „Klientai: …, laukiantys kvietimai: …, iš viso … iš …“; a tile may wrap a text, not split it into new texts); „Pakviesti trenerį“ and „Pakviesti klientą“ forms in cards, the „Treneris“ select inset; the pending list as row cards with „Atšaukti“ as a small danger or secondary button; the link box with „Kopijuoti“.
- [x] No card inside a same-colour card: the shared invitation link box is a `.card` since slice 03, so where this slice puts an invitation form in a card, drop the box's card look there or make the outer one not a card.
- [x] Administrator Gym list (see Deviations: the Plan error stays above the list): each Gym a row card (name, Plan select, usage); „Nauja sporto salė“ form in a card; the owner's link box; a failed Plan change's message readable next to the restored select.
- [x] Markup stays: labels, roles, headings and texts unchanged; only classes (and at most a wrapper) added. All client specs pass unchanged; a needed change to an approved test stops the slice for the author's consent.
- [x] `npx ng test --watch=false` and `npx ng build` in `client/`.
- [x] Manual (see Deviations: port 4201): the author's single walkthrough of the whole client, the only browser check of slices 02–04 (roadmap decision log, 2026-12-10): with 02 and 03 merged, on `ng serve` at desktop width only (see the roadmap's 2026-12-09 decision log entry), every page against the screenshots, following the README's full journey (no README text change). It includes slice 02's cases (the section 7 Targets, a save with Increase, Deload and a new Record, a save with a validation error, a skipped exercise, the coach's decisions page) and slice 03's (a program form with a 400 error on a row, an assignment change). The walk recorded in the notes; the author's adjustments listed under "Adjustments after the walk" and made in one follow-up commit; a bug found stops the slice for the author before any fix.
- [x] Roadmap: step 8 row done, decision log entry; `CLAUDE.md` "Now:" (ask the author before changing it). Summarize and ask the author before committing; show what will be committed.

## Implementation notes

- No package. Templates gain classes only; no wrapper, no text, label, role or heading changed.
- Gym page (`gym.css`): „Planas: …“ and the usage line each a `.tile` in a row under the Gym name, each tile its whole text (600, tabular numbers); „Pakviesti trenerį“ (`.actions`) and the coach select with „Pakviesti klientą“ (`.client-invite`) each a `.card`, the „Treneris“ label small and muted over the base inset select; the link box below them is its own `.card` (slice 03), so no card sits inside another; the pending invitations full width as base table row cards, the expiry date in tabular numbers, „Atšaukti“ a small `.secondary` button (0.9rem as the other row buttons).
- Administrator page (`admin-gyms.css`): the Gym list full width as base table row cards, the name bold (`.name`), the client count tabular (`.clients`), the Plan select the base inset one; „Nauja sporto salė“ form a `.card` (`form.card`), its label small and muted; the owner's link box below the form, again not nested.
- `npx ng build` green; `npx ng test --watch=false`: 20 files, 292 specs passed, none changed.
- Pre-commit check (/code-review medium): no findings.
- Review fixes after /review-changes (author's choices): the Plan error above the list accepted as recorded in Deviations; the usage tile comment in `gym.css` reworded to match Deviations; the disabled Plan select noted below for the walk.
- For the walk: while a Plan change saves, the disabled select takes `--surface` (the row's colour) and loses its inset look (slice 01 base, `select:disabled`); the author decides in the walk.

## Deviations

- The usage tiles keep each text whole („Planas: …“, „Klientai: …, laukiantys kvietimai: …, iš viso … iš …“): no `.tile-value` / `.tile-label` split, which would need new texts or a split text. The text is the tile's content, 600 weight, not the 1.5rem value size.
- A failed Plan change's message stays where it is, a `.form-error` above the Gym list: moving it next to the restored select would change the markup. It is readable (`--danger` on `--bg`). (accepted by the author)
- The program form's two group headings („Serijos ir pakartojimai“, „Svoris ir progresija“) are new texts, against the spec's "no new texts"; the author chose them after the walk (2026-12-10), as a better form than fields wrapping in one block.
- The walk ran on `ng serve --port 4201`, not 4200: the Compose client held 4200 and was left running.

## Adjustments after the walk

- Walk (the author, 2026-12-10): the whole client on `ng serve` at desktop width, as the client, the coach and owner, and the platform administrator; the author's verdict: the whole client looks fine after the two adjustments below. The administrator could not log in at first: the running API container predated `PLATFORM_ADMIN_EMAIL` / `PLATFORM_ADMIN_PASSWORD` in `.env`, so no administrator had been created; recreating only the API container (`docker compose up -d api`, the author's approval) created it, no data reset, no code change.
- Save result and client decisions page (`workout.css`, `client-decisions.css`): „Kitas tikslas“ right-aligned. The right column is as wide as its widest line (the Record with „Naujas rekordas!“), so the Target sat at its left edge, not under the Record's right end.
- Program form (`program-form.ts`, `.html`, `.css`, the author's choice of layout): the exercise select on its own row, then the number fields in two groups, each a nested `<fieldset>` with a small muted uppercase legend, „Serijos ir pakartojimai“ (Serijos, Min., Maks.) and „Svoris ir progresija“ (Pradinis svoris, Prieaugis, Mažinimo dydis, Nesėkmių riba), under a thin rule, four equal columns so the fields line up across groups and cards; „Aukštyn“, „Žemyn“, „Pašalinti“ at the card's top right beside „Pratimas Nr. …“ (CSS only, still last in the tab order). The field list is now `fieldGroups` in the component; validation still reads every number field.
- The disabled Plan select while saving (noted for the walk) stays as it is: the author asked for no change.
- `npx ng build` green; `npx ng test --watch=false`: 20 files, 292 specs passed, none changed.
