---
name: handoff
description: Compact the current conversation into a handoff document for another agent to pick up.
argument-hint: 'What will the next session be used for?'
disable-model-invocation: true
---

Write a handoff document summarising the current conversation so a fresh agent can continue the work. Save it to `docs/handoffs/<YYYY-MM-DD>-<slug>.md` in the workspace root, where `<slug>` is the current git branch name (`git branch --show-current`), which already follows the `KEY-NUM-slug` convention. If the branch is the repo's default branch (`git symbolic-ref --short refs/remotes/origin/HEAD` prints `origin/<branch>`: compare the branch name without the `origin/` prefix) or HEAD is detached, use a short kebab-case topic name instead. If that file already exists, never overwrite it: append `-2`, `-3`, and so on before `.md` (`2026-10-14-ORD-123-first-handoff.md`, `2026-10-14-ORD-123-first-handoff-2.md`) using the first number that is free.

Include a "suggested skills" section in the document, naming which skills the next agent should call the Skill tool for.

Do not duplicate content already captured in other artifacts (specs, plans, ADRs, issues, commits, diffs). Reference them by path or URL instead.

Redact any sensitive information, such as API keys, passwords, tokens, connection strings, user secrets, or personally identifiable information (user data, order delivery details).

If the user passed arguments, treat them as a description of what the next session will focus on and tailor the doc accordingly.
