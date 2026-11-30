---
name: review-changes
description: 'Reviews the changes since a fixed point in three layers: functionality, code structure and code style.'
disable-model-invocation: true
---

Read `${CLAUDE_SKILL_DIR}/../../skill-supplements/review-changes.md` if it exists. It gives the facts of this repository for this skill: who owns which code, which tags a library carries, where the placement rules live, and local terms. It adds facts; it does not change the process. If it does not exist, continue without it and leave out the ownership and Placement checks.

The criteria of each layer are in `criteria.md`. The path is absolute once this skill is loaded; pass it to the sub-agents as is.

Review the diff between `HEAD` and a fixed point the developer gives. There are three layers, in this order of importance:

1. **Functionality.** Does the code do what the ticket asks? This matters most.
2. **Code structure.** Is the code built from small, isolated parts that are easy to read, replace or throw away?
3. **Code style.** Naming and documented repo rules. It only counts once the structure is sound.

The developer who runs this skill usually wrote the change, alone or with an AI agent. They know the functional requirements, but if an agent wrote the code they may not know every technical detail. The goal is a solution that is unambiguous and clear to everyone involved: PO, developer and testers.

Do not invoke `/code-review`, `/simplify` or the `code-review` plugin from this skill. Do not fix anything, and do not run tests; hand the report back.

## Process

Do not read the diff or the changed code before step 5. Until then, use only the commit subjects, file names and change counts (`--oneline`, `--name-only`, `--stat`). The questions in step 3 must come from the ticket alone. A question shaped by the implementation steers the developer towards the answer the code already gives, instead of making them think about what the specification really is.

### 1. Pin the fixed point

Use whatever the developer named (SHA, branch, tag, `origin/master`, `HEAD~5`). If they named none, ask. For a PR, the fixed point is the remote ref of its target branch (for example `origin/master`), and its source branch must already be checked out; if it is not, ask the developer to check it out. Do not switch branches yourself.

- Check that the ref resolves: `git rev-parse <fixed-point>`.
- Check that the range holds no commits from the base branch: `git log --oneline --no-merges <fixed-point>..$(git merge-base HEAD <remote base ref>)`, where the remote base ref is the base branch from the project instructions on the remote, for example `origin/master`. If it lists commits, the diff would also hold work merged in from the base branch, for example when a local `master` is behind `origin/master`. Tell the developer how many commits it lists, suggest the remote base ref as the fixed point, and wait for their answer before going on.
- The diff is `git diff <fixed-point>...HEAD` (three dots, so it compares against the merge-base). Its commits are `git log <fixed-point>..HEAD --oneline`.
- If `git diff --stat <fixed-point>...HEAD` is empty, stop and say so.
- If `git status --porcelain` is not empty, tell the developer that uncommitted changes are not reviewed.
- Files that only a merge commit touched, for example formatting churn from a conflict resolution, are not part of the change. Find them by comparing `git diff --name-only <fixed-point>...HEAD` with `git log <fixed-point>..HEAD --no-merges --name-only --format=`: a file in the first list but not in the second came in through a merge. Name them in the report header and leave them out.

### 2. Find the ticket

Look for the spec in this order:

1. A Jira key, slice or spec path the developer named. What they name wins over a key in the branch name or the commits.
2. A Jira key (`[A-Z]{2,6}-\d+`) in the branch name, then in the commit subjects. Commit bodies often describe the implementation; do not read them for the key. Make sure the key belongs to the change; tokens like `UTF-8` also match the pattern.
3. If nothing is found, ask where the spec is. If there is none, continue without a ticket: the Functionality layer then checks only what needs no ticket, and the report header says so. Never build a spec from the diff.

With a key, read:

- The Jira issue through the Atlassian MCP: summary, description and every comment. `getJiraIssue` reports only how many comments there are; fetch the comments themselves too. If an MCP call fails, say so and continue with the local files.
- Slices under `docs/slices/<KEY>-*/` and the spec `docs/specs/*-<KEY>-*.md`, if they exist. If the developer named a slice, or exactly one slice has Status `in progress`, that is the slice; otherwise ask which one this branch implements. The other slices define what is out of scope.

### 3. Understand what is being built, then ask

Read the ticket fully, until you can describe in plain words what the user will see and do; for a technical ticket, what changes for the code that uses it. Write that description down in two or three sentences: it goes to both sub-agents in step 5 and to the top of the report, so the developer can check your reading of the ticket before the findings.

- **The requirements are clear:** go on to step 4. Do not ask anything.
- **A requirement is unclear, contradicts itself, or leaves a case open:** ask the developer before reviewing, and wait for the answers.

Ask about behaviour only: "what should the buyer see when …?", or for a technical ticket "what should a caller get when …?". Keep each question to one or two short sentences, and ask all of them in one message. Open that message with your description of the change, so the developer can correct your reading before the sub-agents work from it.

If the developer finds a case that was never decided, they may stop the review to settle it with the PO and run it again later.

Without a ticket, skip this step: there is nothing to describe and nothing to ask.

### 4. Gather context

Point the sub-agents at where the facts live; do not restate the facts.

- `../../../CLAUDE.md`, `AGENTS.md` and `.claude/rules/*.md`: the documented standards. Sub-agents already have them in context.
- The `SKILL.md` of each stack skill the project instructions route to for the files in the diff.
- A `../../../README.md`, `adr/` or `GLOSSARY.md` next to the changed code, when one exists.
- The absolute path of the supplement, when it exists. It names the ownership, library tag and placement sources, the skill the sub-agents may invoke for placement, and the repository's terms.

### 5. Run two sub-agents in parallel

Use the Agent tool, subagent type `general-purpose`, with both calls in one message. Every prompt must contain this line, verbatim:

> You are a review sub-agent. Do not invoke the `review-changes`, `code-review` or `simplify` skills, and do not spawn further agents. Read and search files, invoke only the skills this prompt names, and run only the `git` commands given here.

Give both agents the diff command, the commit list, the files to leave out (step 1), your description of the change and the developer's answers (step 3), and the absolute path of `criteria.md` with the sections to read. Point at the file; do not paste or paraphrase it.

**Functionality agent.** Also give it the ticket (the slice first, then the spec and the Jira issue with its comments), and the out-of-scope slices by name. It reads the "Functionality" section. Brief:

> List each requirement the diff implements fully in one line, with the test file that covers it, or "no test". Spend the words on the requirements implemented partly or not at all: quote each one. For a requirement with no code behind it, say "I can't find code that does X", and suggest that changes may not have been committed. Say what is done well, too. For each item give the location (`file:line`), what goes wrong for the user, a suggested fix, and what it breaks (see "What makes a finding"). Under 500 words.

**Code agent.** Also give it the context pointers from step 4. It reads the "Code structure" and "Code style" sections. Brief:

> Review structure first, then style. For each problem give the location (`file:line`), what is wrong in one or two plain sentences, a suggested solution, and what it breaks (see "What makes a finding"). Say what is done well, too. If a finding depends on test behaviour, name the test file and the single-file test command from the project instructions; do not run tests. Under 500 words.

While the sub-agents run, read the diff yourself, for the first time. Step 6 needs your own reading of the code, not only theirs.

### 6. Judge every finding yourself

The sub-agents bring leads, not the report. The report is your judgment, and you must be able to answer "why is this a problem?" for every line in it. A true fact is not yet a problem.

Read "What makes a finding" in `criteria.md` yourself, then check each finding, including the nits that go into a collapsed style line:

1. **Fact.** Read the code behind it. Drop what does not hold. A finding that depends on test behaviour stays an "I think" and names the test file and the single-file command; do not run tests.
2. **Reason.** Name what it breaks, as "What makes a finding" asks. Read the criterion or rule yourself; do not trust the sub-agent's paraphrase.
3. **Fix.** Hold the suggested solution against every criterion, as "What makes a finding" asks.
4. **Place.** Put a problem under its layer, and every question, whatever its layer, under "Please clarify". Merge it with findings that share its root cause.

Add problems the sub-agents missed, and hold them to the same checks. Word what you could not check as a question, or start it with "I think".

### 7. Write the report

Use the [report format](#report-format).

## Report format

```markdown
Compared against `<ref>` · Ticket <KEY, or "none (requirements not checked)"> · Slice <name, when one was used> · Left out: <files that came in through merges, or "nothing"> · Visual design not checked · <when the developer kept a fixed point that step 1 flagged: ⚠️ The diff also holds <N> commits from `<remote base ref>`>

_The change as I read the ticket:_ <the two or three sentences from step 3; leave this line out without a ticket>

## ❓ Please clarify

N. <short question>

## 💼 Functionality (business cases)

<random-positive-encouraging-emoji> <one or two sentences on what is done well, keep it short>

⚠️ _Problems:_ <if you found any>

**N. <Problem in plain words>** (`file:line`)

- _Ticket says:_ <the requirement in its own words, for a missing or partial requirement>
- _What's wrong:_ …
- _Suggested solution:_ …

## ⚙️ Code structure

…same shape, without _Ticket says_…

## 🎨 Code style

…same shape; nits in files a structural problem rewrites collapse to one line…
```

Layout:

- Keep a problem's sub-bullets tight under it, with no blank lines between them.
- When _What's wrong_ or _Suggested solution_ covers several points, nest them as sub-bullets instead of one long sentence.

Writing rules:

- **Short and plain.** No long paragraphs and no jargon. Name the symptom, not the pattern or the rule; cite a rule only when it helps the reader find it.
- **Conversational.** The developer should want to read it and answer. Questions go first, so the developer sees them first.
- **Praise what is good.** Every layer that is in good shape gets a sentence of specific praise. Layers with problems may get one too.
- **One root cause, one problem.** Merge problems that share a cause, even across layers. Put them under the highest layer they affect.
- **No layer needs more than about five problems.** Past that, lead with the ones tied to a ticket requirement, then the ones with the most concrete harm, and fold the rest into one line.
- **Collapse the nits a structural fix will erase.** When the Code structure layer has problems, the style nits in the files those problems rewrite become one line, for example "Naming and ordering nits in `offer-list.component.ts`; I'll list them once the structure is settled." Nits in other files are listed as usual.
- **Leave out empty sections.** If there is nothing to clarify, drop "Please clarify".
