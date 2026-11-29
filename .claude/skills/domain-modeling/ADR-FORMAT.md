# ADR Format

ADRs are markdown files named `NNNN-slug.md` (e.g. `0001-event-sourced-orders.md`).

## Location and scope

Same split as the glossary: system-wide decisions go in the root `docs/adr/`; the decisions of one context go in the `docs/adr/` of that context.

Scope by what the decision constrains, not by who is affected. A decision about the code of one context goes to the ADR directory of that context even when other contexts depend on it and were the reason for the decision: the code that must honour the decision lives in that context, so that is where a reader will look. Use the root directory only when no single context owns the constrained code.

ADRs are shared team decisions and must be committed. Follow the project instructions on whether files under `docs/` are committed; where they are not, use `adr/` in place of `docs/adr/`, at the root and in each context.

Create the directory lazily: only when the first ADR is needed. Number per directory: scan it for the highest existing number and increment by one.

## Template

```md
# {Short title of the decision}

{1-3 sentences: what's the context, what did we decide, and why.}
```

That's it. An ADR can be a single paragraph. The value is in recording _that_ a decision was made and _why_, not in filling out sections.

## Optional sections

Only include these when they add genuine value. Most ADRs won't need them.

- **Status** frontmatter (`proposed | accepted | deprecated | superseded by ADR-NNNN`): useful when decisions are revisited
- **Considered Options**: only when the rejected alternatives are worth remembering
- **Consequences**: only when non-obvious downstream effects need to be called out
- **Links**: Jira issue, PR. A project rule against ticket references in code comments does not apply to ADRs; here the ticket is the decision history.

## When to offer an ADR

The three criteria (hard to reverse, surprising without context, real trade-off) are in `SKILL.md`. A decision that fails any of them is not an ADR; if it is still worth writing down, it belongs in the nearest `README.md`. Use the `near-code-documentation` skill to write it if that skill exists; otherwise follow the skill supplement.

### What qualifies

- **Architectural shape.** "We're using a monorepo." "The write model is event-sourced, the read model is projected into Postgres."
- **Integration patterns between contexts.** "Ordering and Billing communicate via domain events, not synchronous HTTP."
- **Technology choices that carry lock-in.** Database, message bus, auth provider, deployment target. Not every library: just the ones that would take a quarter to swap out.
- **Boundary and scope decisions.** "Customer data is owned by the Customer context; other contexts reference it by ID only." The explicit no-s are as valuable as the yes-s.
- **Deliberate deviations from the obvious path.** "We're using manual SQL instead of an ORM because X." Anything where a reasonable reader would assume the opposite. These stop the next engineer from "fixing" something that was deliberate.
- **Constraints not visible in the code.** "We can't use AWS because of compliance requirements." "Response times must be under 200ms because of the partner API contract."
- **Rejected alternatives when the rejection is non-obvious.** If you considered GraphQL and picked REST for subtle reasons, record it; otherwise someone will suggest GraphQL again in six months.
