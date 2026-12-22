---
title: "setup-dependency-updates"
description: "Keep dependencies current: bots open the updates, an Action merges the routine ones, agents handle the exceptions"
summary: "/workflow:setup-dependency-updates — Dependabot and auto-merge for routine updates, installed in a PR"
date: 2026-12-22
weight: 19
---

> Sets up automated dependency updates in the current repository: a Dependabot configuration and
> a caller for the shared auto-merge Action. It inspects first, shows the plan, asks, and opens a
> pull request.

## The loop

Agents in this workflow are given issues and return pull requests. Dependency freshness belongs
to the whole repository, not to any one issue, so it is kept current by three layers that each do
one job:

| Layer | Who does it | What it does |
|---|---|---|
| 1. Generate updates | Dependabot (or Renovate) | Opens update PRs. Routine updates (patch and minor, by default) arrive grouped, one PR per ecosystem. Each bigger update gets its own PR. |
| 2. Merge routine updates | The shared [Dependabot auto-merge workflow](https://github.com/NimblePros/NimblePros.GitHub.Workflows#dependabot-auto-merge) | Turns on auto-merge for routine Dependabot PRs, so they merge once the required checks pass. No agent and no tokens: it runs even when nobody is working. |
| 3. Handle the exceptions | Agents, through [choose-issue]({{< ref "choose-issue" >}}) | Before choosing the next issue, scans for security alerts, failing or stale bot PRs, major updates with no tracking issue, and missing configuration. These compete with issues on priority. |

All three follow one rule, the **dependency policy**: updates above the auto-update level
(`minor` by default, so every major version) are done in their own issue, never as a side
effect of other work. Dependabot opens them as separate PRs, the Action won't merge them,
`choose-issue` files a tracking issue for each, and
[implement-feature]({{< ref "implement-feature" >}}) won't make one inside an unrelated change.
A repository can lower the level to `patch` with `dependencyAutoUpdateLevel`, or with a
`## Dependency policy` section in `CLAUDE.md`.

`/workflow:setup-dependency-updates` installs layers 1 and 2. Layer 3 needs no setup.

## What the command does

1. **Inspects, changing nothing.** A script reads the default branch's files and reports the
   package ecosystems it finds (NuGet, npm, pip, Docker, GitHub Actions and others) with their
   directories, any existing Dependabot or Renovate configuration or auto-merge workflow, the
   repository's "Allow auto-merge" setting, and whether the default branch requires status
   checks. It also finds the newest release of the shared workflow to pin to.
2. **Shows the plan:** each file as a diff, any setting that would change, and what you still
   have to do yourself.
3. **Asks.** A "no" changes nothing. Turning on "Allow auto-merge" is a separate question.
4. **Applies** on a branch and opens a pull request. It never pushes to the default branch.

The files it adds look like this, for a repository with a solution at the root and a web front
end in `src/web`:

```yaml
# .github/dependabot.yml
version: 2
updates:
  - package-ecosystem: "npm"
    directory: "/src/web"
    schedule:
      interval: "weekly"
    groups:
      npm-minor-and-patch:
        update-types: ["minor", "patch"]
  - package-ecosystem: "nuget"
    directory: "/"
    schedule:
      interval: "weekly"
    groups:
      nuget-minor-and-patch:
        update-types: ["minor", "patch"]
  - package-ecosystem: "github-actions"
    directory: "/"
    schedule:
      interval: "weekly"
    groups:
      actions-minor-and-patch:
        update-types: ["minor", "patch"]
```

```yaml
# .github/workflows/dependabot-automerge.yml
name: Dependabot Auto-Merge

on:
  pull_request:
    types: [opened, synchronize, reopened]

permissions:
  contents: write
  pull-requests: write

jobs:
  automerge:
    if: github.event.pull_request.user.login == 'dependabot[bot]'
    uses: NimblePros/NimblePros.GitHub.Workflows/.github/workflows/dependabot-automerge.yml@<commit SHA> # <release tag>
    with:
      max-update-type: minor
      # Comma-separated dependency names never to auto-merge, for example "Newtonsoft.Json,react".
      # exclude-dependencies: ""
```

The shared workflow is pinned by commit SHA with its release tag in a comment, so Dependabot's
`github-actions` updates keep the pin current. GitHub Actions is always added to the
Dependabot configuration for that reason. If no release of the shared workflow exists yet, the
caller is pinned to the shared repository's current commit instead, marked `# unreleased`.
Dependabot can't update that pin, so the plan says to re-pin it once a release ships.

To keep particular packages out of auto-merge, uncomment `exclude-dependencies` and list them.
Their updates still arrive as PRs, for a person to merge.

## Safety rules

- **No auto-merge without required status checks.** Without them, auto-merge merges a PR
  immediately, before your build or tests run. If the default branch requires none (or they
  can't be read), the command installs `dependabot.yml` alone, says why, and tells you what to
  add. Run it again afterwards to add the caller. It never changes branch protection or rulesets
  itself.
- **"Allow auto-merge" must be on** (Settings > General > Pull Requests). The command offers to
  turn it on, as its own question. If you say no, the caller is left out, since it would fail on
  every Dependabot PR.
- **Existing configuration is merged, not replaced.** With a `dependabot.yml` already in place,
  it proposes only the missing ecosystems, groups and directories. With Renovate, it proposes
  Renovate's own `packageRules` instead of the Action, with `automerge` only when the default
  branch requires status checks. With an auto-merge
  workflow already in place, it adds no second one.
- Pushing a workflow file needs the `workflow` scope on your `gh` token. If the push is refused,
  run `gh auth refresh -s workflow`.

## Configuration

| Setting | Default | Effect |
|---|---|---|
| `dependencyAutoUpdateLevel` | `minor` | `minor`: patch and minor updates are grouped and auto-merged. `patch`: only patch updates are; minor updates get their own PRs and issues too. |
| `dependencyStalePrDays` | `14` | Used by [choose-issue]({{< ref "choose-issue" >}}): a routine bot PR not updated for longer is stale work. |

See the [workflow plugin README](https://github.com/NimblePros/claude-plugins/tree/main/plugins/workflow#configuration)
for where settings live.
