# 01: OpenAPI: the 400 `errors` list and the login 401

**What to build:** the OpenAPI document describes the `errors` list of a 400 on `POST /workouts` and `POST /programs`, and the 401 of `POST /auth/login`, so NSwag generates the error item type and the client stops declaring it by hand. The JSON on the wire does not change. Spec: `docs/specs/2026-12-08-plates-step7.md`, "OpenAPI cleanup".

**Blocked by:** none (step 6 is merged).

**Status:** done

**Branch:** before any change, create `step7-openapi-errors` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No new NuGet or npm package.
- [x] Tests first, shown to the author and approved before implementation (`OpenApiTests`):
  - `POST /workouts` and `POST /programs` document a 400 `application/problem+json` whose schema has an `errors` array; its item has `message` (required) and optional `exerciseIndex`, `exerciseId`, `setNumber`;
  - `POST /auth/login` documents a 401 `application/problem+json` (`ProblemDetails`);
  - the existing OpenAPI tests stay unchanged and green (`ListsTheWorkoutSubmitResponses_200_201_400_409` included).
- [x] A documentation type `RequestErrorsProblemDetails` (`ProblemDetails` plus `errors`) and its item type, the union of `RequestError` and the engine's `ValidationError`; declared with `.Produces<RequestErrorsProblemDetails>(400, "application/problem+json")`. `RequestErrors.Problem` keeps writing the same JSON.
- [x] Login: `.ProducesProblem(StatusCodes.Status401Unauthorized)`.
- [x] Client: `npm run generate:api` against the running Development API; `openapi.json` and the generated `plates-api.ts` committed together. `api-errors.ts` uses the generated item type instead of the hand-written `ApiErrorItem`; its tests stay unchanged and green.
- [x] `dotnet build`, `dotnet test`; `npm test` and `npm run build` in `client/`.
- [x] Update the roadmap row; summarize and ask the author before committing; show what will be committed.

## Implementation notes

- Branch `step7-openapi-errors`. `src/Plates.Api/Errors/RequestErrorsProblemDetails.cs`: `RequestErrorsProblemDetails : ProblemDetails` with a non-nullable `Errors` list (not required), so the schema is a plain `type: array`; the item type `ErrorItem` (the spec's name) is a class whose `Message` uses the `required` keyword, since .NET 10's OpenAPI lists only those in `required`, not positional record parameters (author's note on approving the tests). Both types are documentation only, never constructed; `RequestErrors.Problem` is untouched.
- `POST /workouts` replaces its `.ProducesProblem(400)` with `.Produces<RequestErrorsProblemDetails>(400, "application/problem+json")`; `POST /programs` gains it (it documented no 400 before); `POST /auth/login` gains `.ProducesProblem(401)`.
- Tests: `OpenApiTests.OpenApiDocument_Documents400ErrorsList` (theory, `/workouts` and `/programs`) and `OpenApiDocument_DocumentsLogin401AsProblemDetails`, approved 2026-12-08; existing tests unchanged.
- Client: `openapi.json` and `plates-api.ts` regenerated against the Compose API (rebuilt from the branch). The generated client now types the 400 of `ProgramsClient.create` and `WorkoutsClient.submit` as `RequestErrorsProblemDetails` and the login 401 as `ProblemDetails`; it still throws `ApiException`, so `toPageError` is unchanged in behaviour. `api-errors.ts` drops `ApiErrorItem` for the generated `ErrorItem`; `workout.ts` imports it from `plates-api`. `api-errors.spec.ts` unchanged.
- Integer properties keep the existing `integer | string` schema with a pattern (the web JSON defaults read numbers from strings); NSwag maps them to `number`, as for the other schemas.
- Checked: `dotnet build` (0 warnings), `dotnet test` (500 passed), `npm test` (131 passed), `npm run build`; a wrong login through nginx still answers the same 401 body.
