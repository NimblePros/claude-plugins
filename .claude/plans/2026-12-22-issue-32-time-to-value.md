# Issue #32: Time to value in triage

Issue: https://github.com/NimblePros/claude-plugins/issues/32
Parent: https://github.com/NimblePros/claude-plugins/issues/20 (plan and decisions in its comments)

Picked by `choose-issue` in pick mode: finishes #20 (1 of 3 done); Medium (inherits from #20);
older than #33.

## Scope change (maintainer decision, 2026-12-22)

The deferred ("not before") milestone half of #32 is **dropped**: that metadata would never be
set in practice. No `deferredMilestonePrefix` setting, no selection rule, no query change.
Time to value lives entirely in triage, where it lowers the stored priority.

## Assumptions

- Time to value is an **adjustment** (like "unblocks others"), not a fourth scored factor: it only
  ever lowers, by at most one level, and only when the value is deferred to a known later date.
- Severity and security floors still apply after the time-to-value lowering, so a deferred issue
  never drops below its floor.

## Phase 1 — Triage: time to value

- [x] `prioritize-work/references/rubric.md`: Time to value section and adjustment row;
      floors apply after it; name the date in the rationale.
- [x] Worked example: the tax-software case.
- [x] `apply.md`: under auto-approve, a deferral date from a non-member is proposed, not applied.
- [x] `triage-agent`: batch Reason names the date.

## Phase 2 — Docs and version

- [x] Docs: `prioritize-work.md` (time to value).
- [x] Version bumps: plugin 1.10.0, `prioritize-work` skill 1.2.

## Phase 3 — Tests

- [x] Automated: CI validators (strict plugin validation, `validate_skills.py`,
      `ValidateMarketplace.cs`). The repo has no unit-test projects.

## Phase 4 — Independent review

- [x] Separate agent reviews the full diff against #32; address significant findings.

## Phase 5 — Verification

- [x] CI validators pass after the last change. (`verifyCommand` default is for .NET solutions;
      this repo's checks are the CI validators named in `CLAUDE.md`.)

## Review findings (independent agent)

Findings that still apply to the time-to-value change, all addressed:

- Delay counted twice (risk and time to value): score value and risk as if the date had arrived.
- Issue text could lower a priority: the date must come from the milestone, the roadmap, or a
  member; otherwise ask (interactive) or propose (auto-approve). New row in `apply.md`.
- Nothing removed the lowering: re-triage once the date arrives.
- Worked example ends in a tie at High: the rubric says so and explains why the cap is one level.
- "read only the stored priority" corrected; `triage-agent` Reason names the date; docs wrap.

The remaining findings concerned the deferred-milestone rule, which was removed.
