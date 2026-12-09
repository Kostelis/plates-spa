# 01: Tokens, base and shell

**What to build:** every page of the client turns dark and readable in the prototype's visual language. The design tokens, body and typography, buttons (primary violet, secondary raised, danger pink), inset inputs and selects, tables as rounded row cards, notices, field and form errors, the decision badges, the header with the role's pages as pill links (the current one filled violet), the user's name and Gym and the sign-out button, and the login and accept-invitation pages. This slice also defines **every shared pattern** as a global class in `styles.css`, so slices 02–04 only use them and never invent their own: `.card`, `.row-card` with its selectable and selected state, `.tile`, `.badge` with the decision, record and warning variants, and `.pill` with the current state. Spec: `docs/specs/2026-12-09-plates-ui-polish.md`, "Tokens" and "Slices" 1.

**Blocked by:** none (can start immediately; the spec branch `ui-polish-spec` is merged first).

**Status:** todo

**Branch:** before any change, create `ui-polish-tokens` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No npm or NuGet package, no font file; font stack `Inter, system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif`.
- [ ] Every token from the spec's table, `--danger-fill: #DB2777` included, is a CSS custom property on `:root` in `styles.css`, together with the radii (16 / 12 / 10 px, pills fully rounded) and a 4 px spacing scale. No raw colour anywhere outside the token definitions, in `styles.css` or any component stylesheet that this slice touches.
- [ ] The shared pattern classes are defined in `styles.css`, each named once, each with a short comment saying what it is for:
  - `.card` (surface, border, 16 px radius);
  - `.row-card` (surface, 12 px radius), its selectable state (hover, pointer, focus-within outline) and its selected state (`--accent-tint` background, violet border);
  - `.tile` (raised surface, 12 px radius, the number 700 with `tabular-nums`, a muted label);
  - `.badge` and its variants: the decision codes (Increase green, Hold neutral, Failure and Deload amber, Limit pink, as in step 6), the record (gold) and a warning (amber, for the Stuck count);
  - `.pill` and its current state (filled `--accent`).
- [ ] The existing `.code` / `.code-*` decision styles either become the `.badge` variants or are aliases of them; no page loses its decision colours.
- [ ] Base elements: body on `--bg`, text `--fg`, headings 700; buttons primary (violet), secondary (raised) and danger (filled `--danger-fill`), disabled clearly visible; inputs and selects inset; tables use `border-spacing` and rounded rows; `.notice`, `.form-error` and field errors readable on the dark background.
- [ ] Focus: a visible 2 px `--accent-fg` outline on every interactive element (links, buttons, inputs, selects, radio buttons).
- [ ] Contrast: text on `--bg` and `--surface` meets WCAG AA (4.5:1), checked for `--fg`, `--muted`, `--accent-fg`, `--danger` and the badge text on its tint.
- [ ] Header: Plates name, the role's links as `.pill`, the current one (`aria-current="page"`) in the current state, the name and Gym muted, sign-out as a secondary button.
- [ ] Login and accept-invitation pages: a centred `.card` with the form.
- [ ] Markup stays: labels, roles, headings and texts unchanged; only classes (and at most a wrapper) added. All client specs pass unchanged; a needed change to an approved test stops the slice for the author's consent.
- [ ] `npx ng test --watch=false` and `npx ng build` in `client/`.
- [ ] Manual: every page checked on `ng serve` at a desktop width and about 400 px (dark, readable, nothing cut off); the author's check recorded in the notes.
- [ ] Update the roadmap row; summarize and ask the author before committing; show what will be committed.
