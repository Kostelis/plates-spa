---
name: to-spec
description: 'Use when the user wants the current conversation turned into a spec with no interview. Writes docs/specs; optionally comments on Jira.'
disable-model-invocation: true
---

Read `${CLAUDE_SKILL_DIR}/../../skill-supplements/to-spec.md` if it exists. It gives the facts of this repository for this skill. It adds facts; it does not change the process. If it does not exist, continue without it.

This skill takes the current conversation context and codebase understanding and produces a spec. Do NOT interview the user; just synthesize what you already know.

## Process

1. Explore the repo to understand the current state of the codebase, if you haven't already. If `GLOSSARY-MAP.md` exists, use its vocabulary throughout the spec. If an `adr/` directory exists for the domain you're touching, respect its decisions.

2. Sketch out the seams at which you're going to test the feature. Existing seams should be preferred to new ones. Use the highest seam possible. If new seams are needed, propose them at the highest point you can. The fewer seams across the codebase, the better - the ideal number is one.

Check with the user that these seams match their expectations.

3. Write the spec using the template below to `docs/specs/<YYYY-MM-DD>-<ticket-key>-<slug>.md`. Resolve the ticket key from the conversation: use a key the user stated explicitly for this spec; if none, and exactly one key was mentioned, use it. If several keys were mentioned and none was explicit, confirm before writing: "Use `KEY` (`summary`, if known) for this spec?" If the user declines or no key is known, omit it: `docs/specs/<YYYY-MM-DD>-<slug>.md`, and treat the key as unknown in step 4. Do not search Jira for a key.

4. If a ticket key is known, ask once: "Post this spec as a comment on `KEY`?" On yes, call `atlassianUserInfo` first; if it fails, tell the user to authenticate and stop - the local file is already written. On success, post the spec body as a comment on the ticket. If no key is known, skip this step.

<spec-template>

## Problem Statement

The problem that the user is facing, from the user's perspective.

## Solution

The solution to the problem, from the user's perspective.

## User Stories

A LONG, numbered list of user stories. Each user story should be in the format of:

1. As an <actor>, I want a <feature>, so that <benefit>

<user-story-example>
1. As a mobile bank customer, I want to see balance on my accounts, so that I can make better informed decisions about my spending
</user-story-example>

This list of user stories should be extremely extensive and cover all aspects of the feature.

## Implementation Decisions

A list of implementation decisions that were made. This can include:

- The modules that will be built/modified
- The interfaces of those modules that will be modified
- Technical clarifications from the developer
- Architectural decisions
- Schema changes
- API contracts
- Specific interactions

Do NOT include specific file paths or code snippets. They may end up being outdated very quickly.

Exception: if a prototype produced a snippet that encodes a decision more precisely than prose can (state machine, reducer, schema, type shape), inline it within the relevant decision and note briefly that it came from a prototype. Trim to the decision-rich parts, not a working demo, just the important bits.

## Testing Decisions

A list of testing decisions that were made. Include:

- A description of what makes a good test (only test external behavior, not implementation details)
- Which modules will be tested
- Prior art for the tests (i.e. similar types of tests in the codebase)

## Out of Scope

A description of the things that are out of scope for this spec.

## Further Notes

Any further notes about the feature.

</spec-template>
