---
name: grilling
description: Grill the user relentlessly about a plan, decision, or idea. Use when the user wants to stress-test their thinking, or uses any 'grill' trigger phrases.
---

Read `${CLAUDE_SKILL_DIR}/../../skill-supplements/grilling.md` if it exists. It gives the facts of this repository for this skill. It adds facts; it does not change the process. If it does not exist, continue without it.

Interview the user relentlessly until you reach a shared understanding. Map this as a **design tree**: every decision branches into the decisions that hang off it.

Work the tree in **rounds**. The **frontier** is every decision whose prerequisites are already settled: the questions you can ask _now_ without guessing at answers you haven't heard yet. Ask the whole frontier in one round: number each question and give your recommended answer. Then wait for the user's answers before the next round.

Format a round like so:

```
❓ **Q1** - **<question title>**: <question body, might be multiple paragraphs, including multiple choices>

➡️ <your recommended answer>

---

❓ **Q2** - **<question title>**: <question body, might be multiple paragraphs, including multiple choices>

➡️ <your recommended answer>
```

Each round the user answers reshapes the tree: settled decisions push the frontier outward and unblock questions that depended on them. Recompute the frontier and ask the next round. A question whose answer depends on another question still open in this round belongs to a _later_ round, not this one.

Finding _facts_ is your job, never the user's. When a frontier question needs a fact from the environment (filesystem, tools, etc.), dispatch a sub-agent to find it, and give it the facts from the skill supplement that it needs; don't ask the user for anything you could look up yourself. Don't block on it: a running exploration is an unsettled prerequisite, so only the questions downstream of it wait for the sub-agent to report; ask the rest of the frontier now. The _decisions_ are the user's: put each to them and wait.

Some questions cannot be settled by talking: "does this state model hold up under X then Y", "which of these layouts works", "does this query stay fast on production-sized data". Escalate in this order and stop at the first step that answers the question:

1. Read the code. The code often already decides it.
2. Ask the user. It may be a product decision they already know.
3. Ask the user to check it in the running system: the app (for a web page, with the `claude-in-chrome` skill if it exists), or the API, database and logs. No new code.
4. If a `prototype` skill exists and the question needs a runnable answer (a state model, a UI you have to see), write a `/prototype` prompt for the user to run in a **new session**: the question, the state model or page it concerns, and which branch fits (logic or UI). Do not run the `prototype` skill inside the grilling session; building and screenshotting a prototype fills the context the interview needs. Without a `prototype` skill, or for a question no throwaway program can answer, skip this step.

A question none of these settles is an open question: treat it as an unsettled prerequisite, go on with the rest of the frontier, and list it when you report the session as done.

The session is done when the frontier is empty: every branch of the design tree visited, nothing left silently assumed. Do not act on it until the user confirms you have reached a shared understanding.
