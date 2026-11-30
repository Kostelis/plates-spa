---
name: to-slices
description: 'Use when the user wants a spec, plan, or conversation broken into tracer-bullet slices with blocking edges. Writes docs/slices.'
disable-model-invocation: true
---

# To Slices

Read `${CLAUDE_SKILL_DIR}/../../skill-supplements/to-slices.md` if it exists. It gives the facts of this repository for this skill. It adds facts; it does not change the process. If it does not exist, continue without it.

Break a plan, spec, or conversation into a set of tracer-bullet vertical **slices**, each declaring the slices that **block** it.

## Process

### 1. Gather context

Work from whatever is already in the conversation context. If the user passes a reference as an argument, fetch it and read it in full:

- A spec path (usually under `docs/specs/`): read the file.
- A Jira key: call `atlassianUserInfo` first; if it fails, tell the user to authenticate and stop. On success, read the issue and its comments. Never write to Jira in this skill.

### 2. Explore the codebase (optional)

If you have not already explored the codebase, do so to understand the current state of the code. If `GLOSSARY-MAP.md` exists, use its vocabulary in slice titles and descriptions. If an `adr/` directory exists for the domain you're touching, respect its decisions.

Look for opportunities to prefactor the code to make the implementation easier. "Make the change easy, then make the easy change."

### 3. Draft vertical slices

Break the work into **tracer bullet** slices.

<vertical-slice-rules>

- Each slice cuts a narrow but COMPLETE path through every layer (schema, API, UI, tests): vertical, NOT a horizontal slice of one layer
- A completed slice is demoable or verifiable on its own
- Each slice is sized to fit in a single fresh context window
- Any prefactoring should be done first

</vertical-slice-rules>

Give each slice its **blocking edges**: the other slices that must complete before it can start. A slice with no blockers can start immediately.

**Wide refactors are the exception to vertical slicing.** A **wide refactor** is one mechanical change (rename a column, retype a shared symbol) whose **blast radius** fans across the whole codebase, so a single edit breaks thousands of call sites at once and no vertical slice can land green. Don't force it into a tracer bullet; sequence it as **expand–contract**. First expand: add the new form beside the old so nothing breaks. Then migrate the call sites over in batches sized by blast radius (per package, per directory), each batch its own slice blocked by the expand, keeping CI green batch to batch because the old form still exists. Finally contract: delete the old form once no caller remains, in a slice blocked by every migrate batch. When even the batches can't stay green alone, keep the sequence but let them share an integration branch that all block a final integrate-and-verify slice; green is promised only there.

### 4. Quiz the user

Present the proposed breakdown as a numbered list. For each slice, show:

- **Title**: short descriptive name
- **Blocked by**: which other slices (if any) must complete first
- **What it delivers**: the end-to-end behaviour this slice makes work

Ask the user:

- Does the granularity feel right? (too coarse / too fine)
- Are the blocking edges correct: does each slice only depend on slices that genuinely gate it?
- Should any slices be merged or split further?

Iterate until the user approves the breakdown.

### 5. Write the slices to local files

Write one file per slice under `docs/slices/<feature-slug>/<NN>-<slug>.md`, numbered from `01` in dependency order (blockers first). Each file's "Blocked by" lists the numbers/titles it depends on. Use the slice template below: one slice per file, never a single combined file.

The feature slug is `<ticket-key>-<slug>`. Take the ticket key from the conversation (explicit key in a message, else the most recent key mentioned). If no key is known, use `<slug>` alone. Do not search Jira for a key.

Write every approved slice, including those whose blockers are still todo. The frontier rule below applies to implementation, not to writing files.

Do not create Jira issues or post Jira comments. If the developer wants the slices in Jira, they will ask for it separately.

<slice-template>

# <NN>: <Slice title>

**What to build:** the end-to-end behaviour this slice makes work, from the user's perspective, not a layer-by-layer implementation list.

**Blocked by:** the numbers/titles of the slices that gate this one, or "None (can start immediately)".

**Status:** todo (allowed values: todo, in progress, done)

- [ ] Acceptance criterion 1
- [ ] Acceptance criterion 2

</slice-template>

Avoid specific file paths or code snippets: they go stale fast. Exception: if a prototype produced a snippet that encodes a decision more precisely than prose can (state machine, reducer, schema, type shape), inline it and note briefly that it came from a prototype. Trim to the decision-rich parts, not a working demo, just the important bits.

### 6. Implementing the slices (later, outside this skill)

When implementing, work the **frontier**: any slice whose blockers are all done. For a purely linear chain that means top to bottom.
