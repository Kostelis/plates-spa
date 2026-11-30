# Verification Sources

This file defines the source priority hierarchy and delegation strategy for research mode. The MCP servers of one repository and the location of its installed dependency sources are in the skill supplement (see SKILL.md), not in this file.

## Source Priority Hierarchy

When verifying a claim, use the most specific source available. More specific sources return more authoritative results and consume fewer tokens.

### Priority 1: Project Internal

For questions about this project's code, conventions, architecture, requirements, or decisions.

| Source                         | When to Use                                                    | Tool / Method                                                                          |
| ------------------------------ | -------------------------------------------------------------- | -------------------------------------------------------------------------------------- |
| CLAUDE.md / AGENTS.md / Skills | Project conventions, architecture rules, coding standards      | Already in context — no tool call needed                                               |
| README files, docs/            | Project documentation, setup guides                            | `Read`                                                                                 |
| Codebase (text search)         | Usage patterns, imports, references across the codebase        | `Grep`, `Read`                                                                         |
| Codebase (symbolic/LSP)        | Class/method discovery, symbol overview, structured navigation | The LSP or symbol tools that the project instructions name                             |
| Installed packages             | Exact API signature/types of the installed library version     | `Read` / `Grep` on the installed dependency source; check the version in the lock file or package manifest |
| docs/research/                 | Earlier topic investigations (local notes)                     | `Read` — reuse verified findings before re-researching                                 |
| Jira                           | Task context, requirements, decisions, acceptance criteria     | The Atlassian MCP's issue lookup and JQL search tools                                  |
| Confluence                     | Team knowledge base, ADRs, design docs, runbooks               | The Atlassian MCP's page lookup and search tools                                       |

The exact tool names depend on how the Atlassian MCP is registered (project `.mcp.json` or a plugin). Take them from the tool list of the session.

Codebase is authoritative for "what the system does now." Jira/Confluence is authoritative for "what the system should do." When they diverge, flag it — don't silently pick one.

### Priority 2: Specialized MCP Servers

For questions about specific external libraries, frameworks, or services that have a dedicated MCP server configured in `.mcp.json` or via plugins.

The skill supplement and the project instructions name the dedicated MCP servers of this repository and their domains.

**How to identify available MCPs:** Check `.mcp.json` and `settings.json` `enabledPlugins` for configured servers. If a claim falls within a configured MCP's domain, use it before falling back to context7 or WebSearch.

### Priority 3: Library Documentation (context7)

For questions about any library, framework, SDK, or API not covered by a specialized MCP above.

| Tool                          | Purpose                                               |
| ----------------------------- | ----------------------------------------------------- |
| context7 `resolve-library-id` | Find the library ID in context7's index               |
| context7 `query-docs`         | Fetch up-to-date documentation for a specific library |

The tool name prefix depends on how context7 is registered (a plugin or a project `.mcp.json`). Take it from the tool list of the session.

Context7 covers a broad range of libraries with current documentation. **Use it liberally** — for API signatures, configuration options, migration guides, version-specific behavior, and any library question where training data might be stale. With subagent delegation, context7 payloads stay isolated in the subagent's context, so they do not consume the orchestrator's context capacity (total token usage is not reduced).

Prefer context7 over training data for any library-specific claim. Training data can be months out of date; context7 returns current documentation. The only reason to skip context7 is if a dedicated MCP already covers the library — those are more authoritative for their domain.

Context7 is a discovery tool, not a primary source. Cite the official documentation URL or source file that context7 returned. For the exact behavior of the installed version, the installed dependency source is more authoritative than any documentation site — docs describe the latest release, not the one in the lock file.

### Priority 4: General Web Search

For recent events, releases, deprecations, industry facts, or anything not covered by the sources above.

| Tool        | Purpose                                |
| ----------- | -------------------------------------- |
| `WebSearch` | Search the web for current information |
| `WebFetch`  | Fetch a specific URL for content       |

WebSearch is the broadest source but least authoritative for technical details. Prefer it for recency-sensitive claims (releases, deprecations, recent blog posts) and as a fallback when higher-priority sources return nothing.

## Delegation Strategy

### Why Delegate

Verification tool calls (MCP queries, context7 lookups, Confluence pages, WebSearch) return raw payloads that can be very large — often 5K-50K+ tokens. When these land directly in the orchestrator's context window, they consume smart-zone capacity and degrade reasoning quality for subsequent work. Subagents provide **context isolation**: the raw payload stays in the subagent's context, and only a concise, citation-ready summary returns to the orchestrator.

This project values **quality over speed**. The delegation strategy optimizes for verification accuracy first, token efficiency second, latency third.

### When to Delegate vs Stay Inline

See the routing decision tree in SKILL.md (loaded on activation). This file covers the rationale behind those routing decisions.

### Model Selection Rationale

| Model                      | Use For                                          | Why                                                                                                                 |
| -------------------------- | ------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------- |
| **haiku**                  | Codebase grep/search only (Explore subagent)     | Pure retrieval, no judgment. Fast, cheap, accurate for find-and-report tasks.                                       |
| **sonnet**                 | All verification requiring judgment              | Extended thinking, better tool-use accuracy (MCP-Atlas leader), 6-month newer knowledge cutoff. Quality over speed. |
| **inherit** (parent model) | No subagent — inline answers from loaded context | Already in the orchestrator's context. No tool call overhead.                                                       |

**Why not haiku for verification?** Haiku lacks extended thinking, has lossy summary compression for nuanced details (version caveats, deprecation notices, breaking changes), and loses track in multi-step tasks. A wrong verification defeats the purpose of research-mode. The orchestrator context savings from isolation (~40-54% less orchestrator context consumed, not less total token usage) come from the subagent architecture itself, not from model downgrade.

### Subagent Prompt Template

When spawning a verification subagent, use this prompt structure to get citation-ready output:

```
Verify: [specific claim to check]
Source: [which MCP tool / context7 / WebSearch to use]
Context: [why this matters — version, project specifics, the supplement facts the claim needs]

Return format (concise, citation-ready):
- Verified claim: [exact finding — API signature, behavior, version detail]
- Source: [primary source URL or file path — not the tool query]
- Verbatim quote (if available): use > block
- Confidence: confirmed | partially confirmed | contradicted | not found
- Caveats: [version-specific notes, deprecation warnings, breaking changes]
```

### Preserving Quality Under Delegation

Delegation introduces **lossy compression** — a concise summary of 50K tokens of raw data will drop details. The risk is that the dropped details are exactly what research-mode exists to catch (version caveats, deprecation notices, breaking changes, cross-domain dependencies).

**Mitigations:**

1. **Sonnet for all judgment** — Sonnet with extended thinking is better at deciding what's relevant to include in a summary than Haiku. Use Haiku only for pure retrieval where nothing can be "wrong."

2. **Structured return format** — The template forces subagents to include: verified claim, source, quote, confidence, AND caveats. This prevents silent omission of important qualifiers.

3. **Cross-cutting analysis prompts** — When auditing patterns across many files or domains, explicitly prompt subagents to report relationships, not just counts:

   ```
   Also note: cross-domain dependencies, shared references between
   modules, patterns that reference state or types from other domains,
   and any inconsistencies between domains.
   ```

   Without this, a subagent auditing modules might miss that module A depends on the internal data shape of module B — a detail that only matters when you see both.

4. **Sequential follow-up for cross-referencing** — When the answer depends on combining results from multiple subagents (e.g., comparing access-check coverage against unchecked usages), spawn a sequential sonnet subagent that receives ALL prior summaries and produces the cross-reference. Don't ask the orchestrator to cross-reference raw summaries alone — give a subagent the focused task with full attention budget.

5. **When in doubt, read it yourself** — If a subagent summary feels incomplete or the orchestrator needs more detail to answer confidently, read the specific file directly. Delegation is a default, not a mandate. A single targeted `Read` on a file the subagent flagged is cheap and closes the compression gap.

### Delegation Anti-Patterns

- **Don't delegate already-loaded context.** AGENTS.md states a convention — cite it inline, don't spawn a subagent to confirm.
- **Don't parallelize dependent verification.** If claim B depends on claim A's result, verify A first, then B sequentially. Parallel subagents can't pass results to each other.
- **Don't use haiku for judgment tasks.** "Is this API correct for our framework version?" requires reasoning, not retrieval.
- **Don't spawn subagents for well-known concepts.** "What is dependency injection" doesn't need verification.
- **Don't force delegation when a single Read would suffice.** If verification requires reading one specific file (< 200 lines), inline is simpler and loses nothing.

## Fallback Behavior

```
Primary source fails or returns nothing?
├── Dedicated MCP unavailable → try context7
├── context7 unavailable/rate-limited → try WebSearch
├── WebSearch unavailable → use training data + [Unverified - tools unavailable]
└── All tools unavailable → degrade to uncertainty labels ([Unverified], [Inference])
```

Fallback applies identically whether verification runs inline or via subagent. If a subagent's primary source fails, the subagent follows the same fallback chain internally before returning its summary.
