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

- [x] Resolve config (`triageAutoApply`) and detect the convention by following `prioritize-work`'s
      `references/convention.md`, step 1 only. No roadmap lookup.
- [x] `scripts/select-candidates.graphql`: open issues, oldest first, with assignees, labels,
      milestone, `blockedBy`, sub-issue summary, and issue field values. Paged.
- [x] Eligibility: unassigned, no open `blockedBy`, no `agent-assigned` label.
- [x] Sort: priority level (highest first), milestone due date (earliest first, none last), effort
      (lowest first), age (oldest first). Untriaged after the lowest level.
- [x] Untriaged at the top: offer triage (interactive) or run `prioritize-work` on up to 5 (auto-approve),
      then re-sort.
- [x] Announce the pick in one line with the reason, then go to step 1.
- [x] No eligible issue: stop and report why.

## Phase 2: Wire it in

- [x] `SKILL.md`: step 0 in the workflow table, a "Use this skill when" line for choosing an issue,
      a guardrail against picking the newest issue, and a description update.
- [x] `commands/implement.md`: `$ARGUMENTS` optional; no argument runs step 0.
- [x] `docs/content/workflow/implement-feature.md`: document step 0.
- [x] README and `docs/content/workflow/_index.md`: update where they describe implement-feature.
- [x] Bump `plugin.json` to 1.6.0 and `implement-feature` metadata to 1.5.

## Phase 3: Automated checks

There are no unit tests: the repo ships Markdown and manifests. The automated checks are the CI
validators:

- [x] `claude plugin validate . --strict`, and the same per plugin
- [x] `python scripts/validate_skills.py`
- [x] `dotnet run scripts/ValidateMarketplace.cs`
- [x] Run `select-candidates.graphql` against this repo and check the sort by hand. Expected: #24
      itself is excluded (assigned, `agent-assigned`); #23 is excluded (`agent-assigned`).

## Phase 4: Independent review

- [x] A separate agent with fresh context reviews the full diff against #24's acceptance criteria:
      correctness of the sort and eligibility rules, behaviour with an explicit issue number unchanged,
      auto-approve never asking questions, and issue text treated as data.
- [x] Address all significant findings, or record here why not.

## Phase 5: Verification

- [x] Re-run the Phase 3 checks after the last change. The default `verifyCommand` doesn't apply
      because the repo has no .NET solution.

## Changes made during implementation

- **Parents with open sub-issues are not candidates.** The first query run showed #19 (High)
  winning, but its open sub-issues (#23, #24) are both claimed, so step 2 would have stopped. Its
  sub-issues now compete on their own and inherit its priority when they have none.

## Review notes

A separate agent with fresh context reviewed the first commit and found 2 significant, 9 minor,
and 2 nit findings. All were addressed:

1. *(significant)* Step 0 followed all of `convention.md`, whose check 5 asks or stops. Step 0
   now runs checks 1–4 only, never asks or stops for a convention, skips "Record what you
   detected", and carries on with no convention on a declaration mismatch.
2. *(significant)* Auto-approve was broader than `prioritize-work`'s ("go ahead without asking"),
   and the "never edit issues during triage" guardrail read as contradicted. Auto-approve now
   uses the `prioritize-work` definition, and the guardrail names scope triage (step 2) and
   allows step 0's priority writes only through `prioritize-work`.
3. The triage offer fired only when nothing eligible had a priority. It now also fires when the
   best prioritized pick is at the lowest level and untriaged eligible issues exist.
4. Unattended triage could let an outsider's issue text promote it to the pick. Under
   auto-approve, a priority set this run on an issue whose author isn't OWNER, MEMBER or
   COLLABORATOR ranks as untriaged for this run.
5. "Ruled out" is now defined. A split proposal ends the run, and under auto-approve it is
   reported, not asked.
6. Issues with an open closing PR, or labelled `needs-info`, `duplicate`, `wontfix`, `invalid`
   or `question`, are ineligible.
7. Label and blocker connections carry `totalCount`; overflow is treated as ineligible. Labels
   raised to 100, blockers to 50.
8. Inheritance is one level, from a parent in the candidate list, and counts as a priority.
   Sub-issues of a claimed parent are ineligible.
9. Paging is capped at 10 pages, convention detection reuses the candidate list, and
   calibration is read once for the triage batch.
10. Concurrent runs: `claim.md` now re-reads assignees and labels just before claiming, and
    step 0 moves on to the next issue if someone else got there first.
11. `<skill-dir>` in `convention.md` is spelled out as the `prioritize-work` directory.
12. *(nit)* `/workflow:implement` accepts `#42`, and free text counts as no issue given.
13. *(nit)* Effort wording: "Effort never outranks priority or a milestone."

## Results

- Validators: `claude plugin validate --strict` (marketplace and each plugin),
  `validate_skills.py` (27/27, with `skills-ref` in a venv), and `ValidateMarketplace.cs` all pass.
- `select-candidates.graphql` against this repo: #19 is out (open sub-issues), #23 and #24 are
  out (assigned, `agent-assigned`). Eligible: #18, #20, #21, #26, all Medium. Effort Low ties #18
  and #21; oldest wins, so the pick is **#18**.
