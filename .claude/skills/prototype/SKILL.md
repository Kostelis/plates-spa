---
name: prototype
description: Build a throwaway prototype to answer a design question. Use to sanity-check a state model or logic, or to explore several UI variants.
disable-model-invocation: true
---

# Prototype

Read `${CLAUDE_SKILL_DIR}/../../skill-supplements/prototype.md` if it exists. It gives the facts of this repository for this skill: which branches apply, where the real code and fixtures live, how a logic module lifts into the real code. It adds facts; it does not change the process. If it does not exist, continue without it.

A prototype is **throwaway code that answers a question**. The question decides the shape.

## Pick a branch

Identify which question is being answered, using the user's prompt, the surrounding code, or by asking if the user is around:

- **"Does this logic / state model feel right?"** → [LOGIC.md](LOGIC.md). Build a single shareable HTML file (free-play buttons plus tabbed guided walkthroughs) that pushes the state machine through cases that are hard to reason about on paper, and that a non-developer can drive.
- **"What should this look like?"** → [UI.md](UI.md). Generate several radically different UI variations on a single route, switchable via a URL search param and a floating bottom bar.

The two branches produce very different artifacts, so getting this wrong wastes the whole prototype. When the supplement names a single applicable branch, take it without asking. If the question is genuinely ambiguous and the user isn't reachable, default to whichever branch better matches the surrounding code (a backend module → logic; a page or component → UI) and state the assumption at the top of the prototype.

## Rules that apply to both

1. **Throwaway from day one, and clearly marked as such.** Locate the prototype code where the supplement says. Without one, put it close to where it will actually be used (next to the module or page it's prototyping for) so context is obvious. Name it so a casual reader can see it's a prototype, not production. For throwaway UI routes, obey whatever routing convention the project already uses; don't invent a new top-level structure.
2. **Trivial to run.** A logic demo is a single HTML file the user double-clicks. A UI prototype starts with one command: the dev-server command from the project instructions or the supplement. If it is not there, ask; do not guess. Either way, no thinking required to start it.
3. **No persistence by default.** State lives in memory. Persistence is the thing the prototype is _checking_, not something it should depend on. A logic demo has no exception: it is a single HTML file and stays in memory. A UI prototype whose question explicitly involves a database may hit a scratch DB or a local file with a clear "PROTOTYPE, wipe me" name. Stub server data in memory, seeded from the project's existing fixtures or mock data where it has some. Do not call a shared API or a shared database.
4. **Skip the polish.** No tests, no error handling beyond what makes the prototype _runnable_, no abstractions. The point is to learn something fast.
5. **Surface the state.** After every action (logic) or on every variant switch (UI), print or render the full relevant state so the user can see what changed.
6. **Look at it before handing it over.** Use whichever browser tool is available (for example the `claude-in-chrome` skill): open the HTML file or the prototype route of the running app, click through one walkthrough or every variant, take a screenshot of each, and check the console for errors. If no browser tool can be reached, say the prototype was not opened and why. A prototype nobody has opened is not finished.
7. **Capture it when done.** Fold any validated decision into the real code, then capture the prototype itself as a **primary source**: commit it to a throwaway branch named `TICKET-123-prototype-<name>` (see the `create-branch` skill), never merged to the main branch, and leave a comment on the Jira ticket with the branch name. Capture the answer too (the verdict and the question it settled) in the same Jira comment or the commit message. The main branch keeps only the validated decision.
