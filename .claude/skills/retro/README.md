# retro

User-invoked retrospective on a coding session. It proposes changes to the agent's environment (navigation pointers, automated checks, review standards, steering files, tooling), not to the code. It only proposes; nothing changes until you pick a candidate.

## Source

Based on [mattpocock/skills](https://github.com/mattpocock/skills) (`skills/engineering/retro`, commit `b0618bc`, MIT). Upstream guide: `docs/engineering/retro.md` in the same repo.

## Changes from upstream

- The reviewer agent is `/review-changes`, not `code-review`. Judgement-call rules go to a standards source that `/review-changes` reads, not to `CODING_STANDARDS.md`.
- `.claude/rules/*.md` count as always-loaded steering, the same as `AGENTS.md`/`CLAUDE.md`.
- Step 2 names the Claude Code session log path and sends a past log to a subagent.
- Reads an optional `.claude/skill-supplements/retro.md` with repository facts (check commands, CI, hooks).
- Depends on `writing-for-agents`, which is published with it.
