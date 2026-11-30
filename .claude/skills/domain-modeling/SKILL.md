---
name: domain-modeling
description: Build and sharpen a project's domain model. Use when discussing codebase terminology, writing or editing a GLOSSARY.md, or recording or editing an ADR.
---

# Domain Modeling

Read `${CLAUDE_SKILL_DIR}/../../skill-supplements/domain-modeling.md` if it exists. It gives the facts of this repository for this skill. It adds facts; it does not change the process. If it does not exist, continue without it.

Actively build and sharpen the project's domain model as you design. This is the _active_ discipline: challenging terms, inventing edge-case scenarios, and writing the glossary and decisions down the moment they crystallize. (Merely _reading_ `GLOSSARY.md` for vocabulary is not this skill: that's a one-line habit any skill can do. This skill is for when you're changing the model, not just consuming it.)

## File structure

Most repos have a single context:

```
/
├── GLOSSARY.md
├── docs/
│   └── adr/
│       ├── 0001-event-sourced-orders.md
│       └── 0002-postgres-for-write-model.md
└── src/
```

If a `GLOSSARY-MAP.md` exists at the root, the repo has multiple contexts. The map points to where each one lives:

```
/
├── GLOSSARY-MAP.md
├── docs/
│   └── adr/                          ← system-wide decisions
├── src/
│   ├── ordering/
│   │   ├── GLOSSARY.md
│   │   └── docs/adr/                 ← context-specific decisions
│   └── billing/
│       ├── GLOSSARY.md
│       └── docs/adr/
```

Create files lazily: only when you have something to write. If no `GLOSSARY.md` exists, create one when the first term is resolved. When you create the `GLOSSARY.md` of a context, add the context to `GLOSSARY-MAP.md`. If no `docs/adr/` exists, create it when the first ADR is needed (location and scope: see [ADR-FORMAT.md](./ADR-FORMAT.md)).

## During the session

### Challenge against the glossary

When the user uses a term that conflicts with the existing language in `GLOSSARY.md`, call it out immediately. "Your glossary defines 'cancellation' as X, but you seem to mean Y. Which is it?"

### Sharpen fuzzy language

When the user uses vague or overloaded terms, propose a precise canonical term. "You're saying 'listing': do you mean the Offer or the Order? Those are different things."

When you challenge or sharpen a term, give one concrete scenario that reads differently under each interpretation. "A seller pauses one Offer: under your definition, is the 'listing' gone, or still there but hidden?" A scenario makes the difference tangible; an abstract "which do you mean?" often gets a vague answer back.

If the user is not there to answer (the request is one-shot, or the reply cannot wait), do not stop and do not silently pick: record the most likely canonical term, say in the reply that it is provisional, and ask the question anyway so the next session can close it.

### Discuss concrete scenarios

When domain relationships are being discussed, stress-test them with specific scenarios. Invent scenarios that probe edge cases and force the user to be precise about the boundaries between concepts. The same tool works for single terms (see above).

### Cross-reference with code

When the user states how something works, check whether the code agrees. If you find a contradiction, surface it: "Your code cancels entire Orders, but you just said partial cancellation is possible. Which is right?"

### Update GLOSSARY.md inline

When a term is resolved, update `GLOSSARY.md` right there. Don't batch these up: capture them as they happen. Use the format in [GLOSSARY-FORMAT.md](./GLOSSARY-FORMAT.md).

`GLOSSARY.md` should be totally devoid of implementation details. Do not treat `GLOSSARY.md` as a spec, a scratch pad, or a repository for implementation decisions. It is a glossary and nothing else.

Add the terms under discussion and their direct neighbours (the terms needed to define them), not an inventory of the whole domain. A glossary grows with the conversations that shape it; a 30-term dump written in one pass is mostly guesses nobody has challenged, and it is harder to review than five terms that were actually discussed.

### Offer ADRs sparingly

Only offer to create an ADR when all three are true:

1. **Hard to reverse**: the cost of changing your mind later is meaningful
2. **Surprising without context**: a future reader will wonder "why did they do it this way?"
3. **The result of a real trade-off**: there were genuine alternatives and you picked one for specific reasons

If any of the three is missing, skip the ADR; if still worth writing down, it goes in the nearest `README.md`. Use the `near-code-documentation` skill to write it if that skill exists; otherwise follow the skill supplement. Use the format in [ADR-FORMAT.md](./ADR-FORMAT.md).
