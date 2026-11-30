# What each layer looks for

Read "What makes a finding", then the sections your brief names. "Flag" means report it as a problem; "ask" means report it as a question.

## What makes a finding

- **It names what it breaks:** a ticket requirement, a criterion below, or a documented repo rule (the rule file and the rule). Anything a criterion below allows is not a problem.
- **Without such a reason, only concrete harm counts:** a user-facing bug, or code that breaks when a nearby part changes, said in one sentence. That harm is then its reason. A mistake someone might make in future code is not concrete harm.
- **Its fix holds against every criterion,** not only the one it fixes. A helper that bundles several side effects, or hides steps behind a vague name, trades one problem for another. Find a fix that leaves the code clearer, or drop the finding.
- **When a choice may be deliberate, ask** instead of flagging it.
- **Skip what tooling enforces:** anything a linter, formatter or type checker already catches.

## Functionality

- **Every ticket requirement is implemented.** Anything missing or partial is a problem the developer must fix. Analytics and tracking the ticket specifies are requirements too.
- **No user-facing bugs.** Flag behaviour that is plainly wrong for the user, even where the ticket says nothing about it.
- **No regressions.** When the diff changes code other features use, such as a shared component, service, selector or util, check its callers outside the diff. Flag a caller that now breaks; ask about a caller whose behaviour changes in a way that may be intended.
- **The UI does not contradict itself.** Examples: a control whose visible text contradicts its accessible name, a control that looks clickable but does nothing, or a message that says the opposite of what happens. Flag these.
- **Behaviour that may be intended but looks wrong:** ask about it. Examples: a loading state that never resolves when a request fails, or an error that fails silently. Either can be a deliberate product choice, for example keeping low-priority content on a placeholder instead of showing an error.
- **Behaviour the ticket did not ask for:** ask "was this intended?".
- Out-of-scope slices: their work is neither missing nor extra.
- Without a ticket, only "No user-facing bugs", "No regressions", "The UI does not contradict itself" and "Behaviour that may be intended but looks wrong" apply.

## Code structure

The aim is code that is as simple to read and understand as possible. More boilerplate is acceptable; boilerplate rarely holds logic mistakes.

Domains differ: each has its own practices that fit its own problems. Judge code by these criteria, not by habits from another domain.

- **Each part does one thing.** Every method, component, service and library has one purpose. An event handler may call several single-purpose methods if it reads like a list of steps for that action. Flag one method that does several unrelated things, such as tracking, deciding and acting.
- **Declarative over imperative.** Values are derived from their sources as named steps. One source can feed many derived values, and many consumers can read them. Flag a value kept in sync by hand (set in a subscription, a method or an effect) where it could be derived from its sources.
- **As few divergent paths as possible.** Guard clauses at the edges are fine. Flag business branching that grows inside a block.
- **Business logic lives in one place.** A business rule is a decision the PO could change: a condition, a threshold, a mapping or a calculation. Rules can be unintuitive, and they change, so each one is written down once, where it is easy to review and adjust. Flag the same rule appearing in two or more places, especially across files, even if keeping it in one place means one method keeps an `if`. A sequence of calls is a procedure, not a rule: sibling methods that repeat the same explicit steps are fine.
- **Generic logic may be duplicated.** Rules that are true in any context may repeat. Examples: a clickable element being keyboard accessible, converting a string URL parameter to a number, a null guard. Do not flag these duplicates.
- **New cases are added by composition, not conditions.** When existing code gains a new case, prefer, in this order:
  1. Composition: extract the shared part into a reusable piece (a smaller component, or the kind of reusable feature piece the repository's terms name), and build each case from it.
  2. A modified copy of the existing code for the new case. If the shared part is small, this is as good as composition.
  3. More inputs, parameters or conditions in the existing code. Avoid this.
- **Inputs and parameters only for what changes at runtime.** Anything fixed for the lifetime of a piece is its own piece, not a flag passed in. Flag an input that switches behaviour (a boolean, a mode, a variant) when every caller binds it to a literal; a constant such as an enum member counts as a literal. Check every call site: one caller that binds a signal, a store value or a route parameter makes the input a runtime value. Content inputs such as a label or an icon are not switches, even when every caller binds a literal. Method parameters follow the same rule. Also flag inputs that duplicate data derivable from another input, and inputs that are only passed through to children.
- **State has one owner.** Flag a piece that writes into state owned by another piece, or data that reaches its consumer through a chain of indirections (event → subject → subscription → method).
- **Isolation and replaceability.** A broken part can be replaced or thrown away without touching unrelated code. Flag a change to one feature that needs an edit in code owned by another feature, and a variable that unrelated features both read and write.
- **Placement.** Code sits in the library and layer the repository's placement rules describe; the context pointers say where they are and which skill to invoke. Without them, skip this item.
- **Copies across domains may be deliberate.** One domain may copy code from another to decouple and customise it later. Ask about intent before flagging it; check ownership with the sources in the context pointers.

## Code style

- Breaches of the documented repo rules (`.claude/rules/*.md` and the stack skills): naming, member order, comments, types and so on.
- Dead code: unused inputs, members, types or exports.
- Unnamed thresholds and numbers that hold meaning.
