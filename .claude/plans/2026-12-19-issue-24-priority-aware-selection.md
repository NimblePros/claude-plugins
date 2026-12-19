# Issue 24 — priority-aware issue selection in `implement-feature`

**GitHub Issue**: [#24](https://github.com/NimblePros/claude-plugins/issues/24) · **Parent**: [#19](https://github.com/NimblePros/claude-plugins/issues/19)
(plan comment: https://github.com/NimblePros/claude-plugins/issues/19#issuecomment-7855603965)

## Overview

When `implement-feature` is asked to "choose an issue and implement it", or `/workflow:implement`
runs with no argument, it should pick the most important eligible issue, not the newest one that
`gh issue list` returns first. This adds a step 0, `references/select.md`, that runs only when no
issue was given.

## Assumptions

- `/workflow:triage` (#23) does not exist yet. Step 0 offers `/workflow:triage-issue <n>` for the
  top untriaged candidates, and mentions `/workflow:triage` as the batch option "where available".
  Under auto-approve it runs the `prioritize-work` skill on those candidates one at a time, which
  works today. This is the "run triage first" path the issue says needs #23. It does not need it,
  because `prioritize-work` already handles one issue and auto-approve.
- Auto-approve is the existing `triageAutoApply` setting (or the user saying so). `implement-feature`
  gets no new setting.
- Triage on candidates is capped at the top 5 untriaged ones, so an unattended run on a large
  untriaged backlog stays bounded.
- If the repository has no priority convention in use, step 0 says so and sorts by milestone, then
  age. It doesn't stop. Setting up a convention is `prioritize-work`'s job.
- A parent issue can be picked. Step 2 then pivots to its first eligible sub-issue, as it already
  does. The candidate query reports sub-issue counts so the announcement can say so.
- The candidate list comes from a new `scripts/select-candidates.graphql`. `list-issues.graphql` in
  `prioritize-work` lacks assignees and `blockedBy`, and the two skills should stay independent.
- Version: the issue asks for 1.6.0, assuming #23 ships 1.5.0 first. #23 is in progress in
  parallel, so this follows the issue and uses 1.6.0. Whichever merges second resolves the
  one-line conflict in `plugin.json`. `implement-feature` metadata 1.4 → 1.5.

## Phase 1: Step 0 — `references/select.md`

- [ ] Resolve config (`triageAutoApply`) and detect the convention by following `prioritize-work`'s
      `references/convention.md`, step 1 only. No roadmap lookup.
- [ ] `scripts/select-candidates.graphql`: open issues, oldest first, with assignees, labels,
      milestone, `blockedBy`, sub-issue summary, and issue field values. Paged.
- [ ] Eligibility: unassigned, no open `blockedBy`, no `agent-assigned` label.
- [ ] Sort: priority level (highest first), milestone due date (earliest first, none last), effort
      (lowest first), age (oldest first). Untriaged after the lowest level.
- [ ] Untriaged at the top: offer triage (interactive) or run `prioritize-work` on up to 5 (auto-approve),
      then re-sort.
- [ ] Announce the pick in one line with the reason, then go to step 1.
- [ ] No eligible issue: stop and report why.

## Phase 2: Wire it in

- [ ] `SKILL.md`: step 0 in the workflow table, a "Use this skill when" line for choosing an issue,
      a guardrail against picking the newest issue, and a description update.
- [ ] `commands/implement.md`: `$ARGUMENTS` optional; no argument runs step 0.
- [ ] `docs/content/workflow/implement-feature.md`: document step 0.
- [ ] README and `docs/content/workflow/_index.md`: update where they describe implement-feature.
- [ ] Bump `plugin.json` to 1.6.0 and `implement-feature` metadata to 1.5.

## Phase 3: Automated checks

There are no unit tests: the repo ships Markdown and manifests. The automated checks are the CI
validators:

- [ ] `claude plugin validate . --strict`, and the same per plugin
- [ ] `python scripts/validate_skills.py`
- [ ] `dotnet run scripts/ValidateMarketplace.cs`
- [ ] Run `select-candidates.graphql` against this repo and check the sort by hand. Expected: #24
      itself is excluded (assigned, `agent-assigned`); #23 is excluded (`agent-assigned`).

## Phase 4: Independent review

- [ ] A separate agent with fresh context reviews the full diff against #24's acceptance criteria:
      correctness of the sort and eligibility rules, behaviour with an explicit issue number unchanged,
      auto-approve never asking questions, and issue text treated as data.
- [ ] Address all significant findings, or record here why not.

## Phase 5: Verification

- [ ] Re-run the Phase 3 checks after the last change. The default `verifyCommand` doesn't apply
      because the repo has no .NET solution.
