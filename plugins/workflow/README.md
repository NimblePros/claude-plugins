# workflow

The issue → spec → implementation → review → PR loop, driven through the `gh` CLI.

```bash
claude plugin marketplace add NimblePros/claude-plugins
claude plugin install workflow@nimblepros
```

## Skills

| Skill | Invoke | What it covers |
|---|---|---|
| `feature-specification` | — | Generates a structured feature specification from a GitHub issue. |
| `prioritize-work` | `/workflow:triage-issue`, `/workflow:triage` | Priority triage: detects the repo's priority convention (issue fields such as Priority and Effort, priority labels, or a Projects field), scores issues against already-prioritized ones, sets the values, and comments with the rationale. `/workflow:triage` handles a batch (untriaged, re-prioritize, or all) behind an approval table, with `--auto-approve` for unattended runs. |
| `choose-issue` | `/workflow:choose-issue` | Chooses the next issue to work on: Urgent work first (including anything blocking Urgent work), then finishing features already started, then new work by priority, milestone, what it unblocks, effort, and age. Dependency work competes too: security alerts, failing or stale Dependabot and Renovate PRs, and missing update configuration. Read-only by default; `--implement` starts on the pick. |
| `setup-dependency-updates` | `/workflow:setup-dependency-updates` | Sets up the dependency loop in a repo: a Dependabot configuration that groups routine updates (at or below the auto-update level) into one PR per ecosystem and opens each bigger update on its own, plus a caller for the shared NimblePros auto-merge Action. Inspects first, shows the plan as diffs, asks, and opens a PR. Never overwrites existing Dependabot or Renovate configuration, and never turns on auto-merge without required status checks. |
| `implement-feature` | `/workflow:implement` | End-to-end workflow for an issue: with none named, choose the next issue with `choose-issue`; gather full context, triage scope (pivot to an open sub-issue or propose splitting an epic-sized issue), persist a phased plan, implement, get an independent agent review, verify, open a PR. |
| `commit` | `/workflow:commit` | Generates a commit message following project conventions. |
| `conventional-commit` | — | Conventional Commits message and PR title format. |
| `pr` | `/workflow:pr` | Full PR lifecycle from investigation through deployment verification. |
| `review` | `/workflow:review` | Reviews local diffs or open PRs with parallel agents, verifies claims, and resolves review threads. |

## Agents

| Agent | Purpose |
|---|---|
| `issue-agent` | Reads backlog items, breaks issues into subtasks, updates issues with checklists. |
| `spec-agent` | Turns GitHub issues into implementation-ready specs committed to the repo. |
| `pr-agent` | Runs final quality checks and opens a draft PR using the repo's PR template. |
| `triage-agent` | Read-only priority scorer for a chunk of issues; `/workflow:triage` runs several in parallel and applies the approved rows itself. |

## Configuration

Every skill works with no configuration. To override a default, add
`.tools/nimblepros/config.json` to the repo. The location follows the
[`.tools/` directory spec](https://tools-dir.github.io/spec/):

```json
{
  "plansDir": "docs/implementation-plans",
  "specsDir": "docs/specs",
  "verifyCommand": "dotnet BuildTestFormat.cs",
  "priorityConvention": "issue-field `Priority` (Urgent > High > Medium > Low)",
  "roadmapPath": "docs/roadmap.md",
  "triageAutoApply": false,
  "dependencyAutoUpdateLevel": "minor",
  "dependencyStalePrDays": 14
}
```

| Setting | Default | Used by |
|---|---|---|
| `plansDir` | `.claude/plans` | `implement-feature` |
| `specsDir` | `.claude/specs` | `feature-specification` |
| `verifyCommand` | `dotnet build && dotnet test && dotnet format --verify-no-changes` | `implement-feature` |
| `priorityConvention` | detected | `prioritize-work`. Prefer declaring it in `CLAUDE.md` (see below). |
| `roadmapPath` | `ROADMAP.md`, if present | `prioritize-work`. A roadmap named in `CLAUDE.md` or `AGENTS.md` takes precedence. |
| `triageAutoApply` | `false` | `prioritize-work`, `/workflow:triage-issue`, `/workflow:triage`, and `choose-issue` in pick mode. `true` means unattended runs: no questions, each step's fallback is taken instead, and batch tables apply without approval. |
| `dependencyAutoUpdateLevel` | `minor` | The [dependency policy](references/dependency-policy.md): `patch` or `minor`. Updates above it (every major version, by default) are done in their own issue: `implement-feature` won't make them as a side effect, and `choose-issue` reports bot PRs above it that have no tracking issue. A `## Dependency policy` section in `CLAUDE.md` or `AGENTS.md` takes precedence. |
| `dependencyStalePrDays` | `14` | `choose-issue`. A routine bot PR that isn't failing and hasn't been updated for more than this many days is stale dependency work. |

Every key is optional; omitted keys use the default. Each setting can also come from an
environment variable named `NIMBLEPROS_` plus the key in upper snake case (for example
`NIMBLEPROS_PLANS_DIR` or `NIMBLEPROS_TRIAGE_AUTO_APPLY`). Use one to override a value for a
single session.

**Precedence.** Highest first, decided key by key:

1. the environment variable;
2. `.tools/nimblepros/config.json`;
3. `.claude/nimblepros.json`, the legacy location, which is still read;
4. the default.

A repo can move keys from the legacy file to `.tools/nimblepros/config.json` one at a time.
Where both files set a key, the `.tools` value wins. In a git worktree with no config file of
its own, the files of the repository it lives in are used. Boolean settings accept
`true`/`false`, `1`/`0`, `yes`/`no`, or `on`/`off`.

Skills read these through `scripts/resolve-config.cs`, which applies the precedence and
prints `key=value` lines. It runs identically under bash and PowerShell, and always exits
`0`: a missing or malformed config falls back to defaults so a workflow never stalls on
configuration.

### Issue priority in `CLAUDE.md`

`prioritize-work` detects a repo's priority convention, but a declaration in `CLAUDE.md` (or
`AGENTS.md`) is faster and removes any guessing:

```markdown
## Issue priority

Convention: issue-field `Priority` (Urgent > High > Medium > Low)
Effort: issue-field `Effort` (High > Medium > Low)
Roadmap: docs/roadmap.md
Untriaged = no Priority value. Severity labels (`severity:*`) set a minimum priority.
```

`Convention:` can also be ``labels `P0` > `P1` > `P2` > `P3` `` or
``project <number> field `Priority` (…)``. `Effort:` and `Roadmap:` are optional.

## Requirements

- `git`
- `gh` (GitHub CLI, authenticated — run `gh auth login`)
- .NET 10 SDK — only for `scripts/resolve-config.cs`. Without it, skills fall back to the
  defaults above.
