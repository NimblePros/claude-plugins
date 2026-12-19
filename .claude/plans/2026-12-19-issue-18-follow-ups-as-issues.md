# Issue 18 — file every follow-up as a new issue

**GitHub Issue**: [#18](https://github.com/NimblePros/claude-plugins/issues/18)
(chosen by step 0: Medium priority, Low effort, oldest eligible)

## Overview

`implement-feature` lets deferred work live only in the plan file, the PR body or the chat
summary, none of which anyone revisits. Every follow-up must become a GitHub issue before the PR
is opened, whatever its size, and the PR, plan and summary cite it by number.

## Assumptions

- "Follow-up" = deferred work, a known leftover, or a review finding not done in this PR. A
  finding rejected on its merits (doing it would be wrong) needs only the recorded reason. If
  anyone might still want it done, it is a follow-up.
- Filing follow-up issues needs no extra approval: the triage guardrail ("never create issues
  during scope triage without approval") applies to step 2 only. A follow-up becomes a sub-issue
  of the implemented issue's parent only when the parent is open, unclaimed, and the follow-up is
  in its scope; otherwise the body says "Relates to #parent". Never a sub-issue of the issue being
  closed, because closing it would leave an open sub-issue under a closed parent.
- Follow-up issues are not assigned or labelled `agent-assigned`; they go into the backlog for
  triage like any other issue.
- When the project or user forbids creating issues, the follow-up is listed in the PR body and the
  summary as "not filed: <reason>". That is the only allowed deferral wording without a number.
- Version: workflow plugin 1.6.0 → 1.7.0 (behavior change), `implement-feature` metadata 1.5 →
  1.6.
- No automated tests exist for skill prose. The CI validators are the checks.

## Phase 1: Skill rules

- [x] `references/implement.md`: every finding left undone, and any deferred work found while
      implementing, gets a new issue (no "if significant"). Specify the issue body
      ("Follow-up from #NNN / PR"), self-contained scope and acceptance criteria, and linking.
      Rejected-on-merits findings need only the reason in the plan.
- [x] `references/pull-request.md`: create follow-up issues before `gh pr create`; PR body has a
      "Follow-ups" list with issue numbers; chat summary lists follow-up issues by number.
- [x] `references/plan.md`: the review phase includes filing an issue for each follow-up and
      recording its number in the plan.
- [x] `SKILL.md`: guardrails require an issue for every follow-up, say where a skip reason goes,
      and forbid deferral wording without an issue number.

## Phase 2: Docs and version

- [x] `docs/content/workflow/implement-feature.md` matches (steps 5 and 6).
- [x] Bump `plugins/workflow/.claude-plugin/plugin.json` and the skill metadata version.

## Phase 3: Independent review

- [x] Separate agent with fresh context reviews the diff against #18's acceptance criteria
      (also security, performance, accessibility where relevant).
- [x] Address all significant findings; file an issue for any follow-up (dogfooding the new rule).

## Phase 4: Verification

- [x] `claude plugin validate . --strict`
- [x] `claude plugin validate plugins/<each> --strict`
- [x] `python scripts/validate_skills.py`
- [x] `dotnet run scripts/ValidateMarketplace.cs`

## Review findings (independent agent)

All addressed in the skill text; no follow-up issues were needed.

1. PR number never reached the follow-up issue: step 6 now edits each follow-up to
   `Follow-up from #NNN / PR #MMM`.
2. Filing could stand in for fixing a significant finding: now explicitly does not; deferral only
   when out of scope or the user agrees (SKILL.md guardrail too).
3. Security findings on public repos: reported privately or `not filed: security-sensitive`.
4. Unconditional sub-issue link: only for an open, unclaimed parent whose scope fits.
5. Approval ambiguity vs. triage rule: stated that filing needs no separate approval.
6. Duplicates on re-runs: check the plan and search open issues first.
7. Command completeness: number from the printed URL, area labels when sure, heredoc body.
8. Inconsistent "not filed" wording: one definition in implement.md, referenced elsewhere.
9. Draft PRs / no-PR runs: in-PR work is not a follow-up; file before step 6 regardless.
10. Untrusted text laundering: write bodies in your own words.
11. Code comments: added to the deferral-wording guardrail.
12. Docs: parent wording, line wrap, and "Step 4's" → "Step 5's" review reference.
