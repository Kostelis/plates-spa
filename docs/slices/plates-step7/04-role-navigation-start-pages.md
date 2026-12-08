# 04: Role navigation and start pages

**What to build:** every role has a start page and header links to the pages it may open; the "no pages yet" page goes away. Pages added by later slices start here as routes with a heading only. `toPageError` also reads the dictionary form of `errors`. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: navigation and start pages".

**Blocked by:** 01 (regenerated client).

**Status:** not started

**Branch:** before any change, create `step7-client-navigation` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No new npm package.
- [ ] Tests first, shown to the author and approved before implementation:
  - start page, first match: coach → `/clients`, client → `/workout`, owner → `/gym`, administrator → `/admin/gyms` (after login and for `/` and unknown URLs);
  - header links per role in the spec's order (Treniruotė; Klientai, Programos; Sporto salė; Sporto salės); an owner who is also a coach sees Klientai, Programos and Sporto salė; the current page's link is marked;
  - a page of another role sends the user to their own start page;
  - `toPageError` returns field errors for a 400 with `errors` as `{ field: [messages] }`, keeps the list form as before.
- [ ] `login.spec.ts` and `session.spec.ts` change only where they expect `/welcome` (consent given 2026-12-08); every other approved test stays unchanged; if another must change, stop and ask.
- [ ] `welcome/` and `noPagesYetGuard` removed; placeholder routes `/gym`, `/admin/gyms`, `/programs` with `roleGuard`.
- [ ] New UI texts listed for the author's approval.
- [ ] `npm test`, `npm run build`; `dotnet build`, `dotnet test` (regression). Update the roadmap row; summarize and ask before committing.

## Implementation notes

(Filled in while the slice is built.)
