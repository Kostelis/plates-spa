# 05: Docker Compose with nginx, demo walkthrough

**What to build:** `docker compose up --build` starts PostgreSQL, the API and the client, so the whole section 7 scenario runs in the browser on the real stack. The README explains how to run, test and regenerate the client, and walks the demo through the browser. Spec: `docs/specs/2026-12-06-plates-client.md`, "Docker Compose and nginx".

**Blocked by:** 03 (Workout errors, fewer sets and skipped exercises), 04 (Coach's client list and a client's decisions).

**Status:** done on branch `client-compose-demo` (not merged)

**Branch:** before any change, create `client-compose-demo` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Before writing the Dockerfile: check the current Node 24 and nginx (alpine) image tags and tell the author which tags are pinned and why.
- [x] A multi-stage Dockerfile in `client/`: a Node 24 stage runs `npm ci` and the production build; an nginx stage serves the result. A `client/.dockerignore` keeps `node_modules` and build output out of the context.
- [x] nginx config: serves the app on port 80; unknown paths fall back to `index.html`; `/api/` is proxied to `http://api:8080/` with the prefix stripped.
- [x] A `client` service in `docker-compose.yml`: built from `client/`, `4200:80`, `depends_on: api`. No new `.env` entry. The API stays on 8080 for the OpenAPI document and `generate:api`.
- [x] Verified by hand on the running stack and reported to the author: http://localhost:4200 serves the app; a deep link (e.g. `/clients`) reloads without a 404; `/api/me` without a token answers 401 through the proxy.
- [x] README:
  - the Projects table lists `client/`; Prerequisites add Node 24;
  - Run: `docker compose up --build` now also serves the client on http://localhost:4200;
  - client development: `npm ci`, `npm start` (`ng serve` with the `/api` proxy, the API from Compose on 8080), `npm test`, `npm run build`;
  - regenerating the API client: start the API, `npm run generate:api`, commit the snapshot and the generated file together;
  - "Presenting the demo" walks section 7 through the browser: sign in as `klientas@plates.example` (Targets 60 kg and 47,5 kg), log squat 60 × 8, 8, 8 and bench press 47,5 × 7, 5, 4 (squat 65 kg DIDINTI, Record 76,0; bench press 42,5 kg MAŽINTI); in a second tab sign in as `treneris@plates.example` (Stuck 1, both workouts' decisions with reasons); back as the client, log a 1000 kg set (rejected under the set with „2-osios serijos svoris 1000 kg viršija 500 kg ribą“, nothing changes). The OpenAPI flow stays as the alternative and for the deferred pages' endpoints; the reset (`docker compose down -v`) is unchanged.
- [x] The section 7 walkthrough was run once on the stack started from an empty volume, and the result reported to the author.
- [x] No backend change. `npm test` and `npm run build` pass in `client/`; `dotnet build` and `dotnet test` still pass.
- [x] Summarize the changes and ask the author before committing; show what will be committed.

## Implementation notes

- **Images (author, 2026-12-06): floating tags, matching the repo's style (`postgres:18`, `sdk:10.0`):** `node:24-alpine` (build) and `nginx:1.30-alpine` (serve; 1.30 is nginx's stable branch, 1.31 mainline). Checked on the Docker Hub API by digest. Today they resolve to Node 24.23.0 (npm 11.21.3) on Alpine 3.25.0 (the same digest as `node:24.23.0-alpine3.25`) and nginx 1.30.8 on Alpine 3.24.4 (the same digest as `stable-alpine`). `lts-alpine` and `current-alpine` already point to a newer major than 24. The lockfile pins the npm dependencies; `packageManager` (`npm@11.16.0`) is only advisory, since the image does not enable corepack.
- **Files.**
  - `client/Dockerfile`: the build stage runs `npm ci` (package files first, for layer caching) and `npm run build`; the serve stage copies `client/nginx.conf` to `/etc/nginx/conf.d/default.conf` and `dist/plates/browser` (the CLI's default output, `angular.json` sets none) to `/usr/share/nginx/html`. The image builds from the committed `openapi.json` and `plates-api.ts`, with no NSwag step and no running API.
  - `client/.dockerignore`: `node_modules/`, `dist/`, `.angular/`, `out-tsc/`, `coverage/`, `tmp/`. The root `.dockerignore` already keeps `client/` out of the API's context.
  - `client/nginx.conf`: `listen 80`; `location /api/` → `proxy_pass http://api:8080/` (the trailing slash strips the prefix); `location /` → `try_files $uri $uri/ /index.html`.
  - `docker-compose.yml`: service `client`, `build.context: client`, `4200:80`, `depends_on: [api]`. No new `.env` entry.
- **Headers.** `Host $http_host` (the API sees `localhost:4200`, the browser's address, instead of nginx's default `api:8080`), `X-Forwarded-For $remote_addr`, `X-Forwarded-Proto $scheme`. Nothing in the API depends on them today: `AllowedHosts` is `*`, there is no HTTPS redirection or forwarded-headers middleware, and invitation links come from `Invitations:BaseUrl`. `ng serve`'s proxy uses `changeOrigin`, so in development the API sees `localhost:8080`; this makes no difference.
- **Line endings (author, 2026-12-06): every new file is CRLF in the working tree, nginx.conf included; no `.gitattributes`.** The repo has `core.autocrlf=true` (LF in the index). Proven: the built image holds `default.conf` with `\r\n` (checked with `od -c`), `docker compose run --rm --no-deps client nginx -t` reports "syntax is ok", and every curl check passes. nginx's parser treats CR as whitespace.
- **Port 4200.** `ng serve` and the Compose client cannot both bind it. The README's "Client development" starts only `db` and `api` (`docker compose up --build db api`), and `docker compose stop client` frees the port when the whole stack is running.
- **Verified on the stack** (curl through nginx on :4200), first against the running stack, then after `docker compose down -v` (author-approved) and `docker compose up --build -d` from an empty volume:
  - `/` 200 `text/html` with `<app-root>`;
  - `/clients`, `/workout` and `/clients/00000000-0000-0000-0000-000000000000` 200 with `index.html`;
  - `main-*.js` 200 `application/javascript`;
  - `/api/me` without a token 401 `application/problem+json` with `WWW-Authenticate: Bearer`;
  - `/api/openapi/v1.json` 200, which proves the prefix is stripped.

  `/api` without a slash answers nginx's 301 to `/api/`; harmless. On the fresh volume the API log shows "Demo data seeded: coach treneris@plates.example, client klientas@plates.example" (`DEMO_PASSWORD` was checked through the log, without reading `.env`). The log's one `fail:` line is EF Core's first query of `__EFMigrationsHistory` on an empty database, before migrations create the table; expected.
- **Browser walkthrough:** the author ran it on the fresh stack, 2026-12-06, all steps as expected.
- **README.** Projects table (`client/`), Prerequisites (Node 24, client development only), Run (the client on 4200, the `/api/` proxy, the restart line below), "Presenting the demo" rewritten as the browser flow, with the OpenAPI flow kept under "Through the API", "Build and test" (the client's `npm test` and `npm run build`), new "Client development" with "Regenerating the API client". The reset paragraph is unchanged. `client/README.md` (CLI boilerplate) untouched (author).
- **Known limit (author, 2026-12-06):** nginx resolves `api` once at startup. If only the `api` container is recreated (new IP), `/api/` answers 502 until `docker compose restart client`; the README says so in one line. A `resolver` with a variable `proxy_pass` would fix it, but it complicates the prefix stripping.
- **No tests added** (configuration only; the curl checks cover it).
- **Checks.** `npm test` 131/131 (unchanged), `npm run build` without warnings; `dotnet build` 0 warnings; engine 173/173, API 324/324 (no backend change).
