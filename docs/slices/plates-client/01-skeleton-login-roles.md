# 01: Skeleton, generated client, login and role routing

**What to build:** an Angular 21 app in `client/` where a client or a coach signs in with the seeded demo accounts and lands on their own start page, with their name, their Gym and a sign-out button in the header. The app talks to the API only through the NSwag-generated client under `/api`. The start pages are placeholders here: the workout page arrives in 02 and the coach pages in 04. Spec: `docs/specs/2026-12-06-plates-client.md`.

**Blocked by:** none (steps 1–5 are merged).

**Status:** todo

**Branch:** before any change, create `client-skeleton-login` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Before adding packages: check that `@angular/cli` 21 (LTS line, 21.2.x) and `nswag` 14.x exist and are maintained, and tell the author the versions and why each is needed. `ng new` adds only what Angular 21 needs (the `@angular/*` packages, TypeScript, RxJS, Vitest, jsdom); no other package.
- [ ] App created with Angular CLI 21 in `client/`: standalone components, zoneless, strict TypeScript, Vitest unit test builder, plain CSS (no UI kit). `lt` locale registered and `LOCALE_ID` set to `lt`. The repo `.gitignore` covers `client/node_modules/`, `client/dist/` and Angular's cache.
- [ ] Generated client: a committed `nswag.json` (Angular template, interfaces, dates as strings, one client per tag, `API_BASE_URL` injection token) and an npm script `generate:api` that downloads `http://localhost:8080/openapi/v1.json` into a committed snapshot and regenerates the committed TypeScript client from it. The generated file is marked generated and is not edited by hand. `API_BASE_URL` is `/api`.
- [ ] `ng serve` proxies `/api/*` to `http://localhost:8080` with the prefix stripped.
- [ ] Tests first, shown to the author and approved before implementation, through the one seam (page rendered through the real router and generated clients, `HttpTestingController` for the API):
  - login sends `POST /api/auth/login` with email and password, then `GET /api/me` with `Authorization: Bearer <token>`;
  - a client lands on the workout route, a coach (also an owner who is a coach) on the client list route, an owner without the coach role and a platform administrator on `/welcome` with „Šiam vaidmeniui prototipe puslapių dar nėra.“;
  - a 401 on login shows the server's `detail` („Neteisingas el. paštas arba slaptažodis“) and stores nothing;
  - empty email or password shows „Įveskite el. paštą“ / „Įveskite slaptažodį“ and sends nothing;
  - the submit button is disabled while the login request runs;
  - the header shows the user's name and Gym name; „Atsijungti“ clears the session and returns to login;
  - a signed-out user opening any page goes to login; a client opening the coach route goes to the workout route, and the other way round;
  - a 401 on any request other than login, and a token past `expiresAt` when a page opens, sign the user out and show „Sesija baigėsi. Prisijunkite iš naujo.“ on the login page;
  - the session (token, `expiresAt`, name, roles, Gym) lives in sessionStorage: a reload in the same tab (a fresh app with the same storage) stays signed in.
- [ ] One hand-written function turns NSwag's `ApiException` into what pages show (the `errors` list, the `detail`, or „Nepavyko susisiekti su serveriu. Bandykite dar kartą.“), with its `errors` item type declared by hand (spec, "Errors from the generated client"). Login uses it; 02–04 reuse it.
- [ ] One weight formatting helper: „47,5 kg“ (trailing zeros trimmed) and a Record with one decimal („76,0 kg“). One decision label map (Increase DIDINTI, Limit RIBA, Hold IŠLAIKYTI, Failure NESĖKMĖ, Deload MAŽINTI), the client's one place that knows decision codes, so 02 and 04 share it whichever lands first. Both have small tests.
- [ ] No backend change. `npm test` and `npm run build` pass in `client/`; `dotnet build` and `dotnet test` still pass.
- [ ] Summarize the changes and ask the author before committing; show what will be committed.
