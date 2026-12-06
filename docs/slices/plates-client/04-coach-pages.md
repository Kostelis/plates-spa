# 04: Coach's client list and a client's decisions

**What to build:** a signed-in coach sees their own clients with each one's active program and Stuck count, opens a client, and reads every saved workout's decisions with reasons, newest first. This is the coach's side of section 7 in the browser. Spec: `docs/specs/2026-12-06-plates-client.md`, "Pages".

**Blocked by:** 01 (Skeleton, generated client, login and role routing). Independent of 02–03.

**Status:** todo

**Branch:** before any change, create `client-coach-pages` from an up-to-date `main`. When the slice is complete, summarize the changes and ask the author before committing; never commit without approval, never merge.

- [ ] Tests first, shown to the author and approved before implementation, through the one seam, with the section 7 fixtures:
  - the list sends `GET /api/clients` and shows each client's name, program name or „Programa nepriskirta“, and the Stuck count under „Įstrigę pratimai“; a count above zero is highlighted, zero is not;
  - an empty list shows „Klientų dar nėra“;
  - a client's name links to `/clients/{clientId}`;
  - the decisions page sends `GET /api/clients/{id}/decisions` and `GET /api/clients`, and shows the client's name;
  - workouts in the API's order (newest first), each with its date and, per exercise, name, new Target, decision label, the API's reason, „Nesėkmių iš eilės: {n}“ and Record: the section 7 later workout (squat 65 kg DIDINTI, Record 76,0; bench press 42,5 kg MAŽINTI) above the earlier one (squat 60 kg IŠLAIKYTI, Record 74,0; bench press 47,5 kg NESĖKMĖ, „Nesėkmių iš eilės: 1“, Record 58,6);
  - a Limit row is highlighted;
  - no workouts shows „Treniruočių dar nėra“;
  - a 404 shows the API's `detail` („Klientas nerastas“) and no history;
  - „← Visi klientai“ returns to the list.
- [ ] The decision labels and weights use 01's label map and weight helper; the 404 uses 01's error function.
- [ ] No backend change. `npm test` and `npm run build` pass in `client/`; `dotnet build` and `dotnet test` still pass; earlier client tests unchanged.
- [ ] Summarize the changes and ask the author before committing; show what will be committed.
