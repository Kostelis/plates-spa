# 01: OpenAPI: the 400 `errors` list and the login 401

**What to build:** the OpenAPI document describes the `errors` list of a 400 on `POST /workouts` and `POST /programs`, and the 401 of `POST /auth/login`, so NSwag generates the error item type and the client stops declaring it by hand. The JSON on the wire does not change. Spec: `docs/specs/2026-12-08-plates-step7.md`, "OpenAPI cleanup".

**Blocked by:** none (step 6 is merged).

**Status:** not started

**Branch:** before any change, create `step7-openapi-errors` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] No new NuGet or npm package.
- [ ] Tests first, shown to the author and approved before implementation (`OpenApiTests`):
  - `POST /workouts` and `POST /programs` document a 400 `application/problem+json` whose schema has an `errors` array; its item has `message` (required) and optional `exerciseIndex`, `exerciseId`, `setNumber`;
  - `POST /auth/login` documents a 401 `application/problem+json` (`ProblemDetails`);
  - the existing OpenAPI tests stay unchanged and green (`ListsTheWorkoutSubmitResponses_200_201_400_409` included).
- [ ] A documentation type `RequestErrorsProblemDetails` (`ProblemDetails` plus `errors`) and its item type, the union of `RequestError` and the engine's `ValidationError`; declared with `.Produces<RequestErrorsProblemDetails>(400, "application/problem+json")`. `RequestErrors.Problem` keeps writing the same JSON.
- [ ] Login: `.ProducesProblem(StatusCodes.Status401Unauthorized)`.
- [ ] Client: `npm run generate:api` against the running Development API; `openapi.json` and the generated `plates-api.ts` committed together. `api-errors.ts` uses the generated item type instead of the hand-written `ApiErrorItem`; its tests stay unchanged and green.
- [ ] `dotnet build`, `dotnet test`; `npm test` and `npm run build` in `client/`.
- [ ] Update the roadmap row; summarize and ask the author before committing; show what will be committed.

## Implementation notes

(Filled in while the slice is built.)
