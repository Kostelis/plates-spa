# 02: Owner invites clients for a chosen coach

**What to build:** an owner, also one without the coach role, invites a client for a coach of their Gym; the client's coach is the chosen coach. `POST /invitations` takes an optional `coachId`, the Invitation stores it, accepting uses it, the list shows it, and `GET /coaches` gives the owner's form its dropdown. Changes account decision 1 (author, 2026-12-08). Spec: `docs/specs/2026-12-08-plates-step7.md`, "Owner invitations for clients".

**Blocked by:** 01 (the document is regenerated after it).

**Status:** done

**Branch:** before any change, create `step7-owner-client-invitations` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [x] No new NuGet package; the migration uses the existing `dotnet-ef` tool.
- [x] Tests first, shown to the author and approved before implementation:
  - owner without the coach role, `coachId` of a Gym coach → 201; stored `CoachId` is that coach; accepting gives the client that `CoachId`;
  - owner without the coach role, no `coachId` → 400 „Pasirinkite trenerį“ (key `coachId`), nothing stored (**replaces** `Create_ClientRole_ByOwnerWithoutCoachRole_Returns403`; consent given 2026-12-08);
  - owner who is also a coach, no `coachId` → the coach is the owner; with another Gym coach's ID → that coach;
  - coach (not owner): no `coachId` or the own ID → 201 with the caller as coach; another coach's ID → 403, nothing stored;
  - `coachId` with `role = coach` → 400 „Trenerį galima nurodyti tik kviečiant klientą“;
  - `coachId` of a missing user, a client, an owner without the coach role → 400 „Treneris nerastas“;
  - **gym isolation:** `coachId` of another Gym's coach → the same 400 „Treneris nerastas“, nothing stored in either Gym;
  - a client Invitation without `CoachId` (inserted directly, as before the migration) still gives the inviter as the client's coach on accept;
  - the Plan's client limit applies to an owner's client Invitation as to a coach's;
  - `GET /invitations` shows `coach` (`id`, `displayName`) for client Invitations (falls back to the inviter when `CoachId` is null), null for coach Invitations;
  - `GET /coaches` (owner): the Gym's coaches, owner-coach included, in Lithuanian name order; a coach and a client get 403, the administrator 403; **gym isolation:** another Gym's coaches never appear.
- [x] `RolePermissions`: the owner role gains `InviteClients`. Check order in `Create` as listed in the spec (rules 1–7).
- [x] `Invitation.CoachId` (nullable, FK to users, `Restrict`) and one migration; `has-pending-model-changes` reports none afterwards.
- [x] Accept: `CoachId = invitation.CoachId ?? invitation.InvitedById` for a client Invitation.
- [x] `GET /coaches` (tag `Gym`, `InviteCoaches`), through the gym filter only.
- [x] Every approved test other than the one above stays unchanged; if another must change, stop and ask.
- [x] Regenerate the client snapshot and generated file (`npm run generate:api`); `npm test` and `npm run build` still pass.
- [x] `dotnet build`, `dotnet test`. Update the roadmap row; summarize and ask the author before committing; show what will be committed.

## Implementation notes

- Rules 2–6 sit inline in `InviterEndpoints.Create`, in the spec's order, before the Plan limit check (rule 7, unchanged). The caller's roles come from the JWT; the chosen coach is looked up through the gym filter, the caller included, so an owner without the coach role who sends their own ID gets „Treneris nerastas“.
- `GymCoaches.Of(db)` (new, `src/Plates.Api/Gyms/GymCoaches.cs`) is the one "coach of the caller's Gym" query, used by the check and by `GET /coaches`.
- `GET /coaches` returns `CoachResponse` (`id`, `displayName`, the `/me` coach shape), sorted in memory in Lithuanian order. The `lt-LT` comparer moved from `CatalogueEndpoints` into `src/Plates.Api/LithuanianOrder.cs`, shared by both lists (review finding).
- `CreateInvitationRequest` gains `CoachId` (optional); `InvitationResponse` gains `Coach` (`CoachResponse`, the `GET /coaches` item, between `InvitedBy` and `CreatedAt`), `CoachId ?? InvitedById` for client Invitations; that rule is written in the accept and the list, each with a comment pointing at the other (review, author's decision: no shared helper, no backfill).
- `InvitationIssuer.Issue` is unchanged; `Create` sets `CoachId` on the issued Invitation, so test seeding through the issuer still produces Invitations without `CoachId` (the pre-migration case).
- Migration `20261208215411_AddInvitationCoach`: nullable `CoachId`, index, FK `Restrict`; `has-pending-model-changes` reports none.

## Deviations

- Two more approved tests changed, with the author's consent (2026-12-08), because the owner role gaining `InviteClients` breaks them: `PermissionTests.EachRoleGetsItsFlags` (owner row adds `InviteClients`) and `PermissionTests.ACombinedRequirementNeedsEveryFlag` (the owner-only assertion now checks `InviteCoaches | ManagePrograms`). Each carries a one-line comment.
