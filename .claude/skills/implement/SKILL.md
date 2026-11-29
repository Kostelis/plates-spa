---
name: implement
description: 'Implement a piece of work based on a spec or set of slices.'
disable-model-invocation: true
---

Read `${CLAUDE_SKILL_DIR}/../../skill-supplements/implement.md` if it exists. It gives the facts of this repository for this skill. It adds facts; it does not change the process. If it does not exist, continue without it.

Implement the work described by the user in the spec or slices.

If the user passes a reference as an argument, read it in full before starting:

- A slice path (usually under `docs/slices/`) or a spec path (usually under `docs/specs/`): read the file.
- A Jira key: call `atlassianUserInfo` first; if it fails, tell the user to authenticate and stop. On success, read the issue and its comments. Never change the Jira issue status or fields in this skill; adding a comment is allowed.

If the work comes from a local slice file, set its **Status** to `in progress` before you start and to `done` after /review-changes, before /commit. Report each status change to the user in one line. Never change the Jira issue status.

If the implementation differs from the slice, spec or Jira issue, record the deviation: what changed and why. For a local slice or spec file, add a short **Deviations** section to that file before the commit. For a Jira issue, add the note as a Jira comment (`addOrEditJiraIssueComment`) before the commit; do not change the issue status or fields. In both cases, tell the user in one line.

Use /tdd where possible, at pre-agreed seams.

Run typechecking regularly, single test files regularly, and the full test suite once at the end. Take each command from the project instructions. If a command is not there, ask the user for it; do not guess.

Once done, use /review-changes to review the work.

Commit your work to the current branch with /commit.
