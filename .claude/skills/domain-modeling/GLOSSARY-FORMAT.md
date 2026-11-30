# GLOSSARY.md Format

## Structure

```md
# {Context Name}

{One or two sentence description of what this context is and why it exists.}

## Language

**Offer**:
{A one or two sentence description of the term}
_Avoid_: Listing, product, ad

**Order**:
A buyer's purchase of a quantity of one Offer, created at checkout and tracked
through payment and delivery until completion, cancellation or dispute.
_Avoid_: Purchase, transaction, sale

**Seller**:
A user who publishes Offers and delivers what was bought.
_Avoid_: Merchant, vendor
```

## Rules

- **Be opinionated.** When multiple words exist for the same concept, pick the best one and list the others under `_Avoid_`.
- **Keep definitions tight.** One or two sentences max. Define what it IS, not what it does.
- **Only include terms specific to this project's context.** General programming concepts (timeouts, error types, utility patterns) don't belong even if the project uses them extensively. Before adding a term, ask: is this a concept unique to this context, or a general programming concept? Only the former belongs.
- **UI is not the domain.** Pages, routes, screens, overlays, components and their names ("Game Listing page", "Offer Card", "Checkout Modal") are presentation, not language. They show domain concepts; they are not domain concepts. A page that lists Offers gets no entry; Offer does. If a UI name is being used as a domain word in conversation, that is a case for `_Avoid_` under the real term, not a new term.
- **Group terms under subheadings** when natural clusters emerge (for example `### Delivery` for Delivery Method and Delivery Time). If all terms belong to a single cohesive area, a flat list is fine.

## Single vs multi-context repos

**Single context (most repos):** One `GLOSSARY.md` at the repo root.

**Multiple contexts:** A `GLOSSARY-MAP.md` at the repo root lists the contexts, where they live, and how they relate to each other:

```md
# Glossary Map

## Contexts

- [Ordering](./src/ordering/GLOSSARY.md): receives and tracks customer orders
- [Billing](./src/billing/GLOSSARY.md): generates invoices and processes payments
- [Fulfillment](./src/fulfillment/GLOSSARY.md): manages warehouse picking and shipping

## Relationships

- **Ordering → Fulfillment**: Ordering emits `OrderPlaced` events; Fulfillment consumes them to start picking
- **Fulfillment → Billing**: Fulfillment emits `ShipmentDispatched` events; Billing consumes them to generate invoices
- **Ordering ↔ Billing**: Shared types for `CustomerId` and `Money`
```

The skill infers which structure applies:

- If `GLOSSARY-MAP.md` exists, read it to find contexts
- If only a root `GLOSSARY.md` exists, single context
- If neither exists, create a root `GLOSSARY.md` lazily when the first term is resolved

When multiple contexts exist, infer which one the current topic relates to. If unclear, ask.
