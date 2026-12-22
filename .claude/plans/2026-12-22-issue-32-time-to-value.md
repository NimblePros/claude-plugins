# Issue #32: Time to value in triage, and deferred milestones in issue selection

Issue: https://github.com/NimblePros/claude-plugins/issues/32
Parent: https://github.com/NimblePros/claude-plugins/issues/20 (plan and decisions in its comments)

Picked by `choose-issue` in pick mode: finishes #20 (1 of 3 done); Medium (inherits from #20);
older than #33.

## Assumptions

- Time to value is an **adjustment** (like "unblocks others"), not a fourth scored factor: it only
  ever lowers, by at most one level, and only when the value is deferred to a known later date.
- Severity and security floors still apply after the time-to-value lowering, so a deferred issue
  never drops below its floor.
- The deferred-milestone rule matches the issue's **own** milestone title, prefix compared
  case-insensitively after trimming. A parent's milestone is not checked (the query does not
  read it, and the sub-issue's own milestone is the stated signal).
- An issue left out for a deferred milestone still counts for ranking (its priority still flows
  to issues that block it), like every other ineligible issue.
- The #20 plan also mentioned "a description line" as a marker; #32's scope narrowed it to the
  title prefix only.

## Phase 1 — Triage: time to value

- [x] `prioritize-work/references/rubric.md`: Time to value section and adjustment row;
      floors apply after it; name the date in the rationale.
- [x] Worked example: the tax-software case.
- [x] `apply.md` comment rules allow naming the date (no change needed: dates are plain words).

## Phase 2 — Selection: deferred milestones

- [x] `resolve-config.cs`: `deferredMilestonePrefix` (default empty), header comment env list.
- [x] `choose-issue/references/select.md`: read the key; eligibility rule; exclusion reason.
- [x] `choose-issue/SKILL.md` exclusions example.

## Phase 3 — Docs and version

- [x] Plugin README: example JSON, settings row.
- [x] Docs: `choose-issue.md` (eligibility, configuration), `prioritize-work.md` (time to value).
- [x] Version bumps: plugin 1.10.0, skill metadata.

## Phase 4 — Tests

- [x] Automated: CI validators (strict plugin validation, `validate_skills.py`,
      `ValidateMarketplace.cs`). The repo has no unit-test projects.
- [x] `resolve-config.cs` run with default, with env var, and with `.tools` config set.

## Phase 5 — Independent review

- [x] Separate agent reviews the full diff against #32; address significant findings.

## Phase 6 — Verification

- [x] CI validators pass after the last change. (`verifyCommand` default is for .NET solutions;
      this repo's checks are the CI validators named in `CLAUDE.md`.)

## Review findings (independent agent)

All addressed in code or docs:

1. Worked example ends in a tie, and a dated milestone would then favour the deferred bug: the
   example now says so and recommends a "not before" milestone with no due date.
2. Delay counted twice (risk and time to value): score value and risk as if the date had arrived.
3. Issue text could lower a priority: the date must come from the milestone, the roadmap, or a
   member; otherwise ask (interactive) or propose (auto-approve). New row in `apply.md`.
4. A deferred issue pulled its blockers forward: deferred issues are skipped in blocking
   inheritance. (Supersedes assumption 4 above.)
5. Sub-issues of a deferred epic slipped through: the query reads the parent's milestone, and a
   parent in a deferred milestone defers its sub-issues. (Supersedes assumption 3 above.)
6. Nothing removed the lowering: re-triage once the date arrives or the milestone closes.
7. An empty env var can't clear the prefix: documented rather than changing the resolver's
   shared "empty means unset" rule for one key.
8. Matching wording unified (case and leading spaces) across select.md, README and docs, with a
   distinctive-prefix tip.
9. "read only the stored priority" corrected.
10. `triage-agent` Reason now names the date.
11. Docs line wrap fixed.
