# Issue #26: Setup command, example dependabot.yml, and docs for the dependency loop

Issue: https://github.com/NimblePros/claude-plugins/issues/26
Chosen by selection: the only other open issue, #20, has all its sub-issues (#31, #32, #33)
merged and looks ready to close. #26 is the only issue with work left.

## Scope

Already delivered (PR #36): the dependency policy, `dependencyAutoUpdateLevel`,
`dependencyStalePrDays`, the `implement-feature` guardrail, and dependency health in
`choose-issue`.

Delivered here, the rest of #26:

- An example `dependabot.yml` that groups patch and minor updates per ecosystem and leaves
  updates above the level as individual PRs.
- `/workflow:setup-dependency-updates`: inspect (no changes), show the plan as diffs, ask, then
  write `.github/dependabot.yml` and the auto-merge caller workflow on a branch and open a PR.
- A docs page describing the whole loop: bots generate updates, the Action merges routine ones,
  agents handle the exceptions.

Not here: the reusable workflow itself. It is merged in NimblePros/NimblePros.GitHub.Workflows
(issue #9 there, closed), but **no release tag contains it yet**: `v1` and `v1.0.0` predate it.
The command handles that (see assumptions), and the PR says that a release is still needed to
tick that acceptance box.

## Assumptions

- **A skill plus a command**, like `choose-issue`: the `setup-dependency-updates` skill holds the
  steps, and the command is its entry point.
- **Inspection and rendering are a C# script** (`inspect-dependency-setup.cs`), like
  `scan-dependencies.cs`: deterministic ecosystem detection, required-check detection and YAML
  rendering, one JSON result, `--self-test` offline.
- **Ecosystems** come from `git ls-files` (respects `.gitignore`), mapped to Dependabot's
  `package-ecosystem` names. `github-actions` is always included when the caller workflow is
  installed, so Dependabot keeps its pin current.
- **Group shape follows the level:** `minor` → group `["minor", "patch"]`; `patch` → group
  `["patch"]`, so minor updates come as their own PRs too, matching the policy. The caller's
  `max-update-type` is the same level.
- **Pinning the shared workflow:** the newest semver release tag that contains
  `dependabot-automerge.yml`, as `@<sha> # vX.Y.Z` (Dependabot updates SHA pins that carry a
  version comment). If no release contains it, pin to the default branch's head SHA and say that
  Dependabot can't update that pin until a release exists.
- **Required checks unknown** (API unreadable) is treated like **none**: install
  `dependabot.yml`, leave the caller out, explain why.
- **"Allow auto-merge"** off: turning it on is offered as its own yes/no, separate from the file
  changes, and never assumed. Unknown (no admin access): install, and tell the user to check it.
- **Existing configuration** is never overwritten: an existing `dependabot.yml` gets a proposed
  merge (missing ecosystems, missing groups); Renovate gets proposed `packageRules` instead of
  the Action; an existing auto-merge workflow means no second one.
- Branch protection and rulesets are never changed by the command.

## Phase 1: skill, script, and example files

- [x] `skills/setup-dependency-updates/SKILL.md`: inspect → plan → confirm → apply → summary.
- [x] `skills/setup-dependency-updates/scripts/inspect-dependency-setup.cs`: inspection JSON,
      rendered files, `--self-test`.
- [x] `skills/setup-dependency-updates/references/`: `dependabot.yml` and
      `dependabot-automerge.yml` examples, Renovate guidance, existing-config merge rules.
- [x] `commands/setup-dependency-updates.md`.

## Phase 2: wire it in

- [x] `choose-issue`: the `no-config` action points at `/workflow:setup-dependency-updates`
      (`dependency-health.md`, `scan-dependencies.cs`).
- [x] `dependency-policy.md`: the auto-merge row names the command.
- [x] README skills table, plugin version 1.12.0.

## Phase 3: docs

- [x] `docs/content/workflow/setup-dependency-updates.md`: the overall loop and the command.
- [x] `docs/content/workflow/_index.md` skills table.

## Phase 4: tests

- [x] `inspect-dependency-setup.cs --self-test`: ecosystem detection, directory collapsing,
      rendering for `minor` and `patch`, and the example file matches the rendered output.
- [x] Live dry run of the inspection on this repository, recorded in the PR.
- [x] `scan-dependencies.cs --self-test` still passes.

## Phase 5: review

- [x] Independent review by a separate agent with fresh context.
- [x] Address significant findings.
- [x] File an issue for every follow-up, listed here.

## Phase 6: verification

The resolved verify command is the .NET default, but this repo has no .NET solution. Its checks
are the CI validators from `CLAUDE.md`:

- [x] `claude plugin validate . --strict` and per plugin.
- [x] `python scripts/validate_skills.py`.
- [x] `dotnet run scripts/ValidateMarketplace.cs`.

## Review findings (independent agent)

All nine addressed in this PR:

1. Renovate path proposed `automerge` without required checks: now only when checks are present;
   grouping is per manager.
2. Caller installed while "Allow auto-merge" is off: the setting is asked about before writing,
   and the caller is dropped if it stays off.
3. Auto-merge workflow detection: `gh pr merge ... --auto` in any order and common third-party
   actions are detected; `fetch-metadata` alone no longer counts.
4. Directories: outermost NuGet anchors plus stray projects; npm/Cargo workspace members and
   Maven/Gradle modules collapse to the root (a nested lock file keeps a separate project).
5. Unreleased pin documented; only a 404 moves the release search on.
6. Apply step: refuses a dirty tree, stages only its paths, branches from the inspected ref,
   returns to the original branch.
7. Invalid `--level` adds a note; `.claude/CLAUDE.md` is listed.
8. YAML quoting escapes; directories are no longer truncated.
9. Wording for the `patch` level; `exclude-dependencies` shown in the caller.

## Follow-ups

- NimblePros/NimblePros.GitHub.Workflows#11: release a version that includes
  `dependabot-automerge.yml` (the last open #26 criterion).
- #37: `choose-issue` should report a failing auto-merge check as a setup problem, not a build
  failure.
