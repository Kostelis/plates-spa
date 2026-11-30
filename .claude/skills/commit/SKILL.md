---
name: commit
description: Use when the user asks to commit changes, create a commit, or generate/write a commit message ("commit this", "commit", "make a commit"). Stages context and writes a commit message following the project's commit guidelines.
allowed-tools: Bash(git status), Bash(git diff:*), Bash(git add:*), Bash(git restore --staged:*), Bash(git commit -m:*), Bash(git commit -F:*), Bash(git log:*)
---

# Commit

Generate and create a commit for the current changes, following the conventions
below.

## Context

- Current git status: !`git status`
- Staged changes: !`git diff --cached`
- Unstaged changes: !`git diff`
- Recent commit style: !`git log --oneline -10`

## Commit message rules

**Repo overrides:** if `.ai/commit/commit-guidelines.md` exists in the repo, read
it first. Any rule in that file overrides the matching rule below (e.g. if it
says "no body" or "no trailers", that wins over the body format and trailer
guidance here). Rules below that the file does not address still apply.

### Core principles

- Write for a non-technical audience — focus on business impact / user-facing change.
- Simple, active voice explaining the "what" and "why".
- One logical change per commit. Split unrelated changes into separate commits.
- Prefer subject-only commits; add a body only when context is needed.
- **Never** add AI co-author signatures or `Co-Authored-By` lines.

### Subject line (required)

- **Limit to 50 characters.**
- **Imperative mood** — "If applied, this commit will…".
- **Capitalize the first letter; no trailing period.**
- Be specific — avoid vague terms like "fix bug" or "update code".

Good: `Add user profile validation to registration form`,
`Fix checkout button not responding on mobile devices`.
Bad: `fix stuff` (vague), `Fixed the bug with users` (past tense, vague).

### Body (when needed)

- Blank line between subject and body; wrap at 72 chars.
- Explain the what and why, not the how (the diff shows the how).

```
Fix checkout timeout on slow network connections

Users were experiencing failed checkouts when payment processing took
longer than 30 seconds, especially international customers on slower
connections.

Increases timeout from 30s to 90s and adds retry with exponential backoff.
```

### Optional conventional-commit prefix

`<type>: <description>` where type ∈ `feat | fix | docs | refactor | test | chore`.
Add `!` for breaking changes (`feat!: …`).

### Avoid

Technical jargon (package/function names, implementation detail), multiple
unrelated changes, oversized commits, vague messages.

## Your task

1. If there are no changes at all (nothing staged or unstaged), tell the user
   there is nothing to commit and stop.
2. Stage only the files belonging to the task we just worked on. Use the
   conversation context to decide what is related — never `git add -A` / `git
add .` blindly. If something is already staged, verify it is relevant and
   unstage anything that is not with `git restore --staged <file>`.
3. Leave unrelated changes alone: stray files, leftovers from a previous task,
   or generated documents that are not part of this change must stay unstaged.
   If you are unsure whether a changed file belongs, ask the user rather than
   assuming — and if the working tree mixes unrelated changes, list them and
   confirm the split before committing.
4. Write a message per the rules above, applying any repo overrides.
5. Show the proposed message (and exactly which files will be committed) to the
   user, then create the commit.

Never use `--no-verify` — it skips the repo's husky hooks.
