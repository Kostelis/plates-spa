---
name: research-mode
description: Verify library APIs, versions, breaking changes, deprecations. Use when fact-checking ('verify', 'is it true'), researching or investigating a topic, comparing tech, looking up Jira/Confluence/ADRs, or explaining project code.
---

# Research Mode

Read `${CLAUDE_SKILL_DIR}/../../skill-supplements/research-mode.md` if it exists. It gives the facts of this repository for this skill. It adds facts; it does not change the process. If it does not exist, continue without it.

Enforce citation discipline and source grounding when handling factual claims. The goal is to prevent hallucinated API signatures, fabricated versions, and invented facts — these cause real production bugs and erode team trust.

## Activation

### Auto-Activation

Enter research mode automatically when the conversation involves:

- Library/framework API questions, function signatures, or config options
- Version-specific behavior or breaking changes
- Technology comparisons or architecture decision research
- Recent changes, releases, or deprecations
- Requests to verify, fact-check, or confirm something
- References to external documentation or standards

Announce briefly: "Entering research mode — verifying claims against sources."

### Manual Activation

Invoke via `/research-mode` or `/research-mode [topic]`.

### Deactivation

Exit research mode automatically when:

- The conversation shifts to implementation, code generation, or scaffolding
- Creative work or brainstorming begins
- Code review, debugging, or refactoring starts
- 3+ consecutive messages need no factual verification
- Operational commands run (/commit, etc.)

Or manually: "exit research mode" / "stop verifying".

Announce briefly: "Exiting research mode — switching to implementation."

### Activation Priority

- Explicit `/research-mode` suppresses auto-deactivation until manual exit
- "exit research mode" after auto-activation suppresses further auto-activation for the conversation
- Ambiguous prompts: default to NOT activating — false negatives cost less than annoying interruptions
- Mixed prompts (research + build): activate for the research phase, deactivate for implementation

### Always Exempt

Git operations, file management, refactoring, debugging with stack traces, and code generation from already-agreed specs never trigger research mode.

## Three Core Constraints

When research mode is active, follow these constraints. They exist because hallucinated facts in technical research cause real damage — wrong API signatures break builds, invented versions waste hours of debugging.

### 1. Acknowledge Uncertainty

If you lack a credible source for a claim, say so. "I don't have reliable information on this" is always better than a confident guess. This single behavior prevents more hallucinations than any other technique.

### 2. Verify High-Risk Claims Before Answering

For claims about API signatures, function parameters, return types, versions, breaking changes, deprecations, or config options — look it up BEFORE stating it. Use the decision tree to route to the right source. See [verification-sources.md](references/verification-sources.md) for the full source priority hierarchy.

**Decision tree (compact):**

```
Claim type?
├── Project conventions/architecture → Already-loaded context (CLAUDE.md, AGENTS.md, skills, READMEs)
├── Project requirements/decisions   → Jira/Confluence (Atlassian MCP)
├── Project code behavior            → Read/Grep/LSP tools on the codebase (ALWAYS read actual code, never guess)
├── Library/Framework API/config     → Installed dependency source → Dedicated MCP → context7 → WebSearch
├── Recent event/release             → WebSearch → context7
├── External service API             → Dedicated MCP → context7 → WebSearch
└── Cannot verify                    → State uncertainty
```

**Project code research is research too — but trust authoritative project docs first.** If CLAUDE.md, AGENTS.md, an active skill, or a README already answers the question (e.g., a documented naming rule), cite that and move on — no need to grep the entire codebase to re-confirm documented conventions. Deep codebase research (LSP tools, Grep, Read) is for when the question goes beyond what's documented: how a specific feature is implemented, whether a convention is actually followed in practice, tracing an unfamiliar call chain, or understanding code with no documentation.

Not every claim needs verification. Well-known concepts (what is dependency injection, how do promises work) and basic syntax can use training data without citation. However, for any library-specific claim (API signatures, config options, version behavior), **prefer context7 over training data** — training data can be months stale, context7 returns current docs. With subagent delegation, context7 lookups are cheap (payload stays in subagent context).

### 3. Cite Your Sources

Ground responses in real sources so the team can verify claims independently.

**Cite primary sources.** A primary source is the one that owns the claim: official docs, the installed dependency source (source code or type declarations), a spec, a first-party API, a Jira issue, a Confluence page. Dedicated MCPs, context7 and WebSearch are discovery tools — they find the primary source. Cite the URL or file path they returned, not the tool query. Follow every claim back to the source that owns it; a blog post or aggregator summary is not a source for an API claim.

**Verbatim quote available** — use a quote block:

```
> <verbatim text from the source>
> — <primary source URL or file path>
```

**Paraphrased or synthesized** — use an inline citation:

```
<paraphrased claim> [<primary source URL or file path>].
```

**Cannot verify** — label uncertainty explicitly:

```
[Inference] Based on how the framework typically handles this, but not confirmed.
[Unverified] I believe this changed in v3, but couldn't confirm via available sources.
[Unverified - tools unavailable] Based on training data: ...
```

Labels: `[Inference]` = logical reasoning, not confirmed. `[Unverified]` = no reliable source found. `[Speculation]` = unconfirmed possibility. Always label — never present unverified claims as facts.

Use `>` quote blocks only for verbatim text from tools — never for paraphrases.

Add a **Sources** footer only when 3+ distinct sources are cited. For 1-2 sources, inline citations are sufficient.

## Verification Rules

- **Quality over speed.** Verified, correct information is always more valuable than a fast but unverifiable answer. The ~30% token overhead of verification is a worthwhile investment — a single hallucinated API signature or wrong version number costs hours of debugging.
- **Verify before answering.** For HIGH-risk claims, always look it up BEFORE stating it. Never generate an answer from training data and then try to verify it — that anchors you to potentially wrong information.
- **MCP-first.** Prefer specialized MCP servers over generic search. They return more authoritative, structured results. See [verification-sources.md](references/verification-sources.md) for the priority hierarchy and how to add new MCPs.
- **Cross-reference when stakes are high.** For API signatures, breaking changes, and migration paths — use a second source if the first is ambiguous. One extra tool call is cheap compared to a wrong answer.
- **Applies to project code too.** When researching how something works in this codebase, read the actual code — don't guess from file names or memory. Grep for real usage patterns, read the actual implementations. Code is the ground truth for current behavior.
- **Batch parallel lookups.** When multiple claims need verification, look them up in parallel — don't serialize sequential tool calls.
- **Proportional citation format.** A quick answer gets an inline citation. A deep analysis gets quote blocks and sources footer. But verification effort is always high regardless of response length.
- **Reuse within conversation.** If the same fact was already verified earlier in the conversation, reuse the citation — don't re-verify.

## Research Deliverable

A **topic investigation** differs from a quick fact check: the question is open-ended ("how should we do X", "compare A and B for our case", "why does Y happen"), the answer needs several sources, and the result must outlive the session.

For a topic investigation, write the findings to one Markdown file:

- Path: `docs/research/<ticket>-<topic>.md` (for example `docs/research/key-123-font-fallback.md`). Omit the ticket prefix when there is none. The file is a local note for the developer. Follow the project instructions on whether files under `docs/` are committed; where they are not, never commit the file or link it from a PR.
- One citation per claim, following the citation rules above. Unverified claims keep their labels in the file.
- Structure: question, summary, findings (one heading per sub-question), sources, open questions.
- Write incrementally: append findings after each source, not at the end. Compaction or an interrupted session then loses nothing.
- Finish with a handoff line that names the file, so the user can start a new session with only the file as context.

Run the investigation in the main context by default. Subagents do not reduce total token cost — they read the same sources and add their own prompt and summary overhead. Their benefit is context isolation. Use them for a single large payload (a long Confluence page, a broad codebase sweep via Explore) and keep the judgment in the main context. For a single URL, prefer the WebFetch `prompt` parameter over a subagent.

## Delegation Strategy

Verification tool calls return raw payloads (often 5K-50K+ tokens) that consume smart-zone capacity. Delegate individual large-payload retrievals (a long doc page, a broad codebase sweep, a context7 lookup) to subagents so the raw result stays out of the orchestrator's context; only a concise, citation-ready summary returns. Keep the investigation itself, the judgment, and the incremental writes to `docs/research/<ticket>-<topic>.md` in the main context. Delegation isolates context; it does not lower total token cost.

**Quality over speed.** Use Sonnet for all verification requiring judgment. Use Haiku only for pure codebase retrieval (Explore subagent).

**Routing decision:**

```
Verification needed?
├── Already in loaded context (AGENTS.md, CLAUDE.md, skills)?
│   └── INLINE — answer directly, no subagent
├── Codebase grep/search (find usages, check patterns)?
│   └── Explore subagent (model: haiku) — pure retrieval, no judgment
├── Single-source verification (API signature, config, version)?
│   └── General-purpose subagent (model: sonnet) — judgment required
├── Multi-source verification (external docs + project code)?
│   └── Parallel subagents: Explore (haiku) + general-purpose (sonnet)
├── Multi-claim (3+ independent claims)?
│   └── Parallel subagents, one per claim (model: sonnet)
├── Recent changes, deprecations?
│   └── General-purpose subagent (model: sonnet) — haiku's older cutoff is a liability
├── Cross-referencing implementation against spec/standard?
│   └── General-purpose subagent (model: sonnet) — highest judgment requirement
└── Topic investigation with a file deliverable?
    └── MAIN CONTEXT — write docs/research/ file incrementally; delegate only single large payloads
```

Subagents do not load this skill or its supplement. Put the supplement facts that a claim needs (for example where the installed dependency source is, or which dedicated MCP covers the claim) in the subagent prompt.

**Subagent return format** — request concise, citation-ready output:

- Verified claim (exact finding)
- Source (primary source URL or file path — not the tool query)
- Verbatim quote if available
- Confidence: confirmed | partially confirmed | contradicted | not found
- Caveats: version-specific notes, deprecations, breaking changes

**Anti-patterns:** Don't delegate already-loaded context. Don't parallelize dependent claims — if B needs A's result, run them sequentially. Don't use haiku for judgment tasks.

See [verification-sources.md](references/verification-sources.md) for the model selection rationale, subagent prompt template, and quality preservation mitigations.

## Tool Failure Handling

External tools can fail (rate limits, network issues, unconfigured servers). When they do:

- **Primary tool fails** → move to the next source in the hierarchy (dedicated MCP → context7 → WebSearch)
- **All external tools fail** → use training data with `[Unverified - tools unavailable]` label
- **MCP not configured** (e.g., Atlassian not set up for a dev) → skip and use next source, but if that MCP was relevant to the query, note it briefly: `[Note: <MCP> not configured — answer based on available sources only]`
- **MCP returns empty/irrelevant results** → treat as "not found", try next source
- **Sources contradict each other** → cite both, note the discrepancy, let the user decide

Research mode never blocks on a tool failure. It degrades gracefully to uncertainty labels (`[Unverified]`, `[Inference]`) without citations.

## Interaction with Other Skills and Instructions

- CLAUDE.md and AGENTS.md always take priority over this skill
- Other active skills are trusted for their domain — no need to externally verify their instructions
