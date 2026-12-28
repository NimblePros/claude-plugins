# Issue #37: report a failing auto-merge check on a bot PR as a setup problem

https://github.com/NimblePros/claude-plugins/issues/37 (follow-up from #26 / PR #38)

## Problem

`scan-dependencies.cs` counts the failing `automerge` check from the shared
`dependabot-automerge.yml` workflow as a build failure. `choose-issue` then reports every
routine Dependabot PR as `failing-pr` with "fix the build or tests". The real fix is a
repository setting: "Allow auto-merge" or required status checks on the default branch.

## Assumptions

- An auto-merge check is a check whose **name** matches `auto[-_ ]?merge` (case-insensitive).
  The shared workflow's check is named `automerge / automerge`. The workflow name isn't used: a
  build job in a workflow named for auto-merge is still a build failure.
- The configuration problem is a new item kind, `auto-merge-setup`. Like `untracked-major`, it
  is **not ranked** and is never picked as work, because the fix is an admin setting, not code.
  It appears once per repository in its own report section, listing the affected PRs.
- A PR whose only failing checks are auto-merge checks is `excluded` with a reason pointing at
  the setup item. It is not reported as stale either, because the setup problem is what stops it
  from merging. A PR that also has other failing checks stays `failing-pr`, but only the
  non-auto-merge checks are listed, and it is also counted in the setup item.
- To pick the action, the scan reads the "Allow auto-merge" setting (`allow_auto_merge`, needs
  admin access) and the default branch's required status checks (rulesets plus classic branch
  protection, as `inspect-dependency-setup.cs` does). These run only when the setup item exists.
  What can't be read is reported as "unknown", and the action names both possible fixes.

## Phase 1: scan

- [x] Split failing checks into auto-merge and other checks (`IsAutoMergeCheck`).
- [x] Exclude bot PRs whose only failing checks are auto-merge checks; keep the rest as
      `failing-pr` with only the other checks.
- [x] Emit one `auto-merge-setup` item per repository with `prs`, `allowAutoMerge`,
      `requiredChecks`, reason and action.
- [x] Pure `AutoMergeSetupAction(allow, requiredChecks, branch)` for the action text.

## Phase 2: tests (`--self-test`)

- [x] Check-classification cases: the shared workflow's check, spaced and hyphenated names,
      a status context, an ordinary build check, and a build job in a combined workflow.
- [x] Split cases: only auto-merge failing, both failing, only build failing.
- [x] Action-text cases: setting off, no required checks, both, both fine, both unknown.

## Phase 3: docs

- [x] `choose-issue/references/dependency-health.md`: the new kind, the exclusion, the report
      section.
- [x] `docs/content/workflow/choose-issue.md`: one paragraph on the setup problem.
- [x] Bump the workflow plugin's patch version (1.12.0 -> 1.12.1).

## Phase 4: independent review

- [x] Review of the full diff by a separate agent with fresh context.
- [x] Address all significant findings, or record why one is skipped. All six fixed:
  1. The action now says to re-run the failed auto-merge job (the workflow runs only on PR
     open/update), and "settings look right" starts with a re-run.
  2. Matching uses the check name only, so a build job in a combined workflow isn't hidden
     (new self-test case).
  3. Dropped "excluded dependency" from the log hint: exclusions skip, they don't fail.
  4. Auto-merge failures are recorded before the claimed/draft checks.
  5. The note says why "Allow auto-merge" couldn't be read; docs say only that setting usually
     needs admin access.
  6. Re-wrapped dependency-health.md and extended the "left out" justification.

## Phase 5: verification

- [x] `dotnet scan-dependencies.cs --self-test` passes.
- [x] A live run against this repository and ardalis/CleanArchitecture still produces valid JSON
      (no live repository with a failing auto-merge check was found; the fixtures cover it).
- [x] Repository validators: `claude plugin validate . --strict`, each plugin,
      `python scripts/validate_skills.py`, `dotnet run scripts/ValidateMarketplace.cs`.
