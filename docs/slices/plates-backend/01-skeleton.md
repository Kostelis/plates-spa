# 01: Skeleton

**What to build:** a developer clones the repo, runs one command to start PostgreSQL and the API, and one command to build and test everything. The solution has the engine library (no packages), the Web API (references the engine, publishes an OpenAPI document), and the two xUnit test projects, all on .NET 10.

**Blocked by:** None (can start immediately).

**Status:** done

**Branch:** before any change, create `solution-skeleton-setup` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] Solution with the engine library, the Web API, engine unit tests and API integration tests; the engine has no NuGet packages and no reference to EF Core or ASP.NET Core.
- [x] The API publishes an OpenAPI document in Development.
- [x] `docker compose up` starts PostgreSQL and the API; no password or secret is committed (environment variables or user secrets).
- [x] `.gitignore` covers .NET build output and keeps the existing entries (`CLAUDE.md`, `csharp-homework.md`, `docs/`, `.claude/`).
- [x] `README.md` lists the run and test commands.
- [x] One placeholder test per test project; `dotnet build` and `dotnet test` pass.
- [x] Every NuGet package added is checked to exist and be maintained, with the reason given.
- [x] Homework row #7 (more than one assembly) filled in.
