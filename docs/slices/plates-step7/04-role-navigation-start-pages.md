# 04: Role navigation and start pages

**What to build:** every role has a start page and header links to the pages it may open; the "no pages yet" page goes away. Pages added by later slices start here as routes with a heading only. `toPageError` also reads the dictionary form of `errors`. Spec: `docs/specs/2026-12-08-plates-step7.md`, "Client: navigation and start pages".

**Blocked by:** 01 (regenerated client).

**Status:** done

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

- Start pages and header links come from two ordered lists: `startPages` in `auth/guards.ts` (first match: coach, client, owner, `platform-admin`) and `pageLinks` in `app.ts` (Treniruotė, Klientai, Programos, Sporto salė, Sporto salės, each shown for its role). `startPageFor` falls back to `/login` for a user with none of the four roles (never expected).
- `roleGuard` takes the `Role` type (the API's role names) and is the only guard; `noPagesYetGuard`, `guardFor` and `welcome/` are removed.
- The current link uses `routerLinkActive` (class `current`) with `ariaCurrentWhenActive="page"`; matching is by prefix, so `/clients/:clientId` marks Klientai and later `/programs/...` pages mark Programos.
- Placeholder pages with a heading only: `gym/gym.ts` (owner, filled by slice 07), `admin/admin-gyms.ts` (administrator, slice 06), `programs/program-list.ts` (coach, slice 08).
- `toPageError` returns `fieldErrors` (`Record<string, string[]>`, keyed as the API sends them) for a 400 whose `errors` is a non-empty object of string arrays; an empty object falls back to `detail`. A `detail` sent with the field errors is kept as `message` (review fix: pages that read only `message` keep showing it). The list form is unchanged.
- Approved tests changed with consent: `login.spec.ts` (the owner and administrator test now expects `/gym` and `/admin/gyms`, the welcome text assertion removed) and `session.spec.ts` (one row: `/welcome` → `/gym`). The other `/welcome` cases in `session.spec.ts` still pass as unknown URLs and are unchanged.
- Approved texts (2026-12-09): header links, headings „Programos“, „Sporto salė“, „Sporto salės“, tab titles „… · Plates“, nav `aria-label` „Puslapiai“.
- No package added. `npm test` 173 passed, `npm run build` ok; `dotnet build` ok, `dotnet test` 543 passed.
