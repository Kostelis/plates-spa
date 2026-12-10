# 01: HTTPS for the browser on the Compose stack

**What to build:** the browser reaches the system over HTTPS, as the design document's section 5 diagram labels it ("HTTPS, JWT"). The client's nginx terminates TLS on `https://localhost:4200` with a self-signed certificate created on first start; plain `http://localhost:4200` is redirected there. nginx keeps proxying `/api/` to the API over the Compose network in plain HTTP (TLS ends at the proxy). No application code changes. Source: `Plates_projektavimo_dokumentas.md`, section 5; no separate spec (configuration only).

**Blocked by:** nothing (steps 1–8 merged).

**Status:** done (merged, PR #46)

**Branch:** before any change, create `https-compose` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Certificate created at container start, not at build time and never committed:
  - a script in `client/` copied to `/docker-entrypoint.d/` in the nginx stage (the official image runs those scripts before nginx starts);
  - if `/etc/nginx/certs/localhost.crt` or `localhost.key` is missing, it runs `openssl req -x509 -newkey rsa:2048 -nodes -days 365 -subj "/CN=localhost" -addext "subjectAltName=DNS:localhost,IP:127.0.0.1"` into that folder; otherwise it does nothing;
  - the nginx stage installs `openssl` (`apk add --no-cache openssl`; the `nginx:1.30-alpine` image has no `openssl` binary, checked 2026-12-10).
- [x] The certificate folder is a bind mount `./client/certs:/etc/nginx/certs`, so it survives `docker compose down -v` and `--build` (a named volume would be wiped before every presentation and the browser would warn again). `client/certs/` goes into `.gitignore` and `client/.dockerignore`.
- [x] `client/nginx.conf`:
  - `listen 443 ssl;` with `ssl_certificate` / `ssl_certificate_key` from `/etc/nginx/certs/`; `ssl_protocols TLSv1.2 TLSv1.3`;
  - `error_page 497 =301 https://$http_host$request_uri;`, so a plain HTTP request on the TLS port (someone typing `http://localhost:4200`) is redirected instead of nginx's 400 page;
  - `/api/` and the SPA fallback are unchanged; `X-Forwarded-Proto $scheme` now sends `https`;
  - no HSTS: on `localhost` it would pin every local port in the browser to HTTPS, including `ng serve`.
- [x] `docker-compose.yml`, service `client`: `4200:443` (was `4200:80`), the bind mount above. Service `api`: `Invitations__BaseUrl: https://localhost:4200`, so invitation links open the HTTPS address; `appsettings.json` keeps `http://localhost:4200` for `ng serve`. The API stays on `http://localhost:8080` for the OpenAPI document and `npm run generate:api` (developer tool, not the browser path).
- [x] Verified by hand on the stack started from an empty volume and reported to the author (curl `-k`, since the certificate is self-signed):
  - `https://localhost:4200/` 200 with `<app-root>`; a deep link (`/clients`) 200 with `index.html`;
  - `https://localhost:4200/api/me` without a token 401 through the proxy;
  - `http://localhost:4200/clients` 301 to `https://localhost:4200/clients`;
  - a second `docker compose up` (and one after `down -v`) reuses the same certificate (same fingerprint, `openssl x509 -fingerprint`);
  - an invitation created through the API returns a link starting with `https://localhost:4200/invite/`;
  - `nginx -t` passes with the CRLF `nginx.conf` and the script (see notes on line endings).
- [x] README:
  - Run: the client on https://localhost:4200; the first start creates `client/certs/` with a self-signed certificate; the browser warns once per browser until the certificate is accepted or trusted;
  - an optional paragraph on trusting it on Windows (import `client/certs/localhost.crt` into "Trusted Root Certification Authorities" of the current user) so the warning disappears; delete `client/certs/` to get a new one;
  - every `http://localhost:4200` in "Presenting the demo" and "Presenting the full journey" becomes `https://localhost:4200`; "Client development" stays on `http://localhost:4200` (`ng serve`).
- [x] The author's browser check on the fresh stack: accept the warning once, sign in, log a workout, copy an invitation link („Kopijuoti“ needs a secure context; `https` counts as one, as `localhost` did).
- [x] No backend or client code change. `npm test` and `npm run build` pass in `client/`; `dotnet build` and `dotnet test` still pass.
- [x] Roadmap: a step 9 row ("HTTPS for the browser", this slice) and a decision log entry; `CLAUDE.md` "Now:" line only with the author's approval.
- [x] Summarize the changes and ask the author before committing; show what will be committed.

## Implementation notes

- **Why at start, not at build:** a key made in the image changes on every `--build`, so the browser would warn after each rebuild. A key in the repo would break the "never commit secrets" rule, even for a self-signed local certificate.
- **Line endings:** hand-written files are CRLF (slice `plates-client/05` proved nginx accepts CR). The entrypoint script is the exception: `sh` reads a CR as part of the command, so the script must reach the image with LF. Either write it LF and add a one-line `.gitattributes` rule for it (`client/*.sh text eol=lf`), or strip CRs in the Dockerfile (`sed -i 's/\r$//'` on the copied file inside the image, which is fine there; the repo rule is about repo files). Ask the author which; the `.gitattributes` rule is the cleaner one. **Author's choice (2026-12-10):** the `.gitattributes` rule, exactly `client/*.sh text eol=lf` (no global rule, no other patterns). Hand-written files stay CRLF; only `client/*.sh` is LF. Check: `file` shows no CRLF for the script, and `git ls-files --eol client/` shows `i/lf w/lf` for it.
- **Entrypoint scripts must be executable:** `chmod +x` in the Dockerfile after `COPY`, since Windows checkouts carry no execute bit; the image skips non-executable scripts with a log line.
- **Known limit:** the certificate is self-signed for `localhost` only; another host name or a real domain needs a real certificate (out of scope, no deployment planned). nginx's existing limit stays: after recreating only the `api` container, `docker compose restart client`.
- **Not included:** HTTPS for the API's own port 8080 and for `ng serve` (developer paths, not the browser-to-system path the design document draws); HSTS (above).
- **Pre-commit check (/code-review low, 2026-12-10):** one finding, applied (see Deviations).
- **Renewal check (2026-12-10):** after rebuilding the client, `nginx -t` passes and the script exits early on the existing valid certificate (same fingerprint `55:B7:19:…:7A:53`). A throwaway certificate in a temporary folder, made in the image with `-days 1` (OpenSSL 3.5 rejects `-days 0`: "Non-positive number"), fails `-checkend 86400`; the script logs "renewed a self-signed certificate" and the new one is valid for 365 days; a second run exits early with the same fingerprint.
- **Review finding (/review-changes, 2026-12-10), applied:** the renewal window and the validity are named at the top of `create-certificate.sh` (`renew_within_seconds=86400`, `valid_days=365`) instead of bare numbers in the `openssl` calls.
- **Author's browser check (2026-12-10)** on the fresh stack: accepted the warning once, signed in, logged a workout, copied and opened an invitation link; all fine.

## Deviations

- **Certificate renewal:** the slice said the script does nothing when both files exist. The bind mount outlives the certificate's 365 days, so nginx would serve an expired certificate after a year (found by the pre-commit /code-review). The script now also creates a new certificate when `openssl x509 -checkend 86400` fails, logging "renewed a self-signed certificate"; the README says a trusted certificate must then be trusted again. Author's choice.
