# 05: Docker Compose with nginx, demo walkthrough

**What to build:** `docker compose up --build` starts PostgreSQL, the API and the client, so the whole section 7 scenario runs in the browser on the real stack. The README explains how to run, test and regenerate the client, and walks the demo through the browser. Spec: `docs/specs/2026-12-06-plates-client.md`, "Docker Compose and nginx".

**Blocked by:** 03 (Workout errors, fewer sets and skipped exercises), 04 (Coach's client list and a client's decisions).

**Status:** todo

**Branch:** before any change, create `client-compose-demo` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Before writing the Dockerfile: check the current Node 24 and nginx (alpine) image tags and tell the author which tags are pinned and why.
- [ ] A multi-stage Dockerfile in `client/`: a Node 24 stage runs `npm ci` and the production build; an nginx stage serves the result. A `client/.dockerignore` keeps `node_modules` and build output out of the context.
- [ ] nginx config: serves the app on port 80; unknown paths fall back to `index.html`; `/api/` is proxied to `http://api:8080/` with the prefix stripped.
- [ ] A `client` service in `docker-compose.yml`: built from `client/`, `4200:80`, `depends_on: api`. No new `.env` entry. The API stays on 8080 for the OpenAPI document and `generate:api`.
- [ ] Verified by hand on the running stack and reported to the author: http://localhost:4200 serves the app; a deep link (e.g. `/clients`) reloads without a 404; `/api/me` without a token answers 401 through the proxy.
- [ ] README:
  - the Projects table lists `client/`; Prerequisites add Node 24;
  - Run: `docker compose up --build` now also serves the client on http://localhost:4200;
  - client development: `npm ci`, `npm start` (`ng serve` with the `/api` proxy, the API from Compose on 8080), `npm test`, `npm run build`;
  - regenerating the API client: start the API, `npm run generate:api`, commit the snapshot and the generated file together;
  - "Presenting the demo" walks section 7 through the browser: sign in as `klientas@plates.example` (Targets 60 kg and 47,5 kg), log squat 60 × 8, 8, 8 and bench press 47,5 × 7, 5, 4 (squat 65 kg DIDINTI, Record 76,0; bench press 42,5 kg MAŽINTI); in a second tab sign in as `treneris@plates.example` (Stuck 1, both workouts' decisions with reasons); back as the client, log a 1000 kg set (rejected under the set with „2-osios serijos svoris 1000 kg viršija 500 kg ribą“, nothing changes). The OpenAPI flow stays as the alternative and for the deferred pages' endpoints; the reset (`docker compose down -v`) is unchanged.
- [ ] The section 7 walkthrough was run once on the stack started from an empty volume, and the result reported to the author.
- [ ] No backend change. `npm test` and `npm run build` pass in `client/`; `dotnet build` and `dotnet test` still pass.
- [ ] Summarize the changes and ask the author before committing; show what will be committed.
