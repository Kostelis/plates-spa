---
name: tdd
description: Use when the user wants to build a feature or fix a bug test-first, mentions TDD or red-green-refactor, or asks for the failing test before the implementation.
---

Read `${CLAUDE_SKILL_DIR}/../../skill-supplements/tdd.md` if it exists. It gives the facts of this repository for this skill. It adds facts; it does not change the process. If it does not exist, continue without it.

# Test-Driven Development

TDD is the red → green loop: one failing test, then only enough code to pass it, repeated. This skill covers the loop and where tests attach. Framework APIs and naming live elsewhere and are required reading on every cycle:

- **REQUIRED:** load the test skills that the project instructions name for test files.
- The project's test rules are binding. When this skill and those rules disagree, the rules win.

## Seams: where tests attach

A **seam** is the public boundary you test at: the interface where you observe behavior without reaching inside. Tests live at seams, never against internals. The project's test skills name the seam of each unit type.

**Agree the seams before writing any test.** List the seams and behaviours you intend to cover and confirm them with the user. You cannot test everything; agreeing up front puts effort on business logic and user-facing behaviour instead of every edge case.

Ask: "What's the public interface, and which seams should we test?"

When the unit's own shape is the open question (which layer, which module), first use the placement or architecture skill that the project instructions name.

Name tests and interfaces in the project's domain language. If `GLOSSARY-MAP.md` exists, use its vocabulary. If an `adr/` directory exists for the area you're touching, respect its decisions. When a test name needs a term the glossary does not define, that is a `domain-modeling` question, not a reason to invent one.

## The loop

One slice at a time: one seam, one behaviour, one test, one minimal implementation.

1. **Red.** Write one test at an agreed seam, named as the project's test standards say. Build the test setup for that seam as the project's test skills say. Run only that test file, with the command from the project instructions; if they do not give one, ask. A unit that needs a new module is scaffolded first; scaffolding a new module is setup, not a cycle. The test must fail for the reason you expect: the missing behaviour, not a typo, a missing dependency, or a setup error. A test that passes immediately proves nothing; fix the test or pick a different behaviour.

2. **Green.** Write the smallest implementation that passes. No speculative branches, no code for the next test. Re-run the same test file.

3. **Refactor.** Tidy the implementation only while the spec stays green; re-run after each change. Cleanup that goes beyond the slice belongs to the `simplify` and `code-review` skills, not to this loop.

4. Repeat from step 1 with the next behaviour. Each new test responds to what the last cycle taught you.

Each cycle runs only the one test file. Finish the feature with the type-check command from the project instructions.

## Mocking

The project's test standards define the mock boundary. If they define none, mock only at system boundaries. What is not correct:

- Spying on the unit's own methods. That tests HOW, not WHAT.
- Asserting call counts or call order on mocked collaborators when an observable outcome (rendered output, emitted event, dispatched action, returned value) can be asserted instead. Assert on a mocked call only when the call _is_ the behaviour: an HTTP request, a dispatched action, a navigation.

## Anti-patterns

- **Horizontal slicing.** All tests first, then all code. Bulk tests describe imagined behaviour and freeze a test structure before the implementation is understood. One test → one implementation → repeat.
- **Tautological test.** The expected value is computed the way the code computes it, or asserted against a production constant. Use the literal the user would see.
- **Implementation-coupled test.** Breaks on a refactor that changes no behaviour. The fix is a different seam, not a looser assertion.
- **Wrong red.** The test fails because of a compile error, a missing dependency in the setup, or the wrong async or timer tool. Fix the setup until the only failure is the missing behaviour.

## Red flags: stop and restart the slice

- Implementation written before its test
- "I'll add the tests after, they cover the same thing"
- Two behaviours in one test
- A test at a seam the user has not confirmed
