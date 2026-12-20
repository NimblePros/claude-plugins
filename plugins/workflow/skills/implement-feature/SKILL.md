---
name: implement-feature
description: End-to-end workflow for implementing, fixing, or otherwise working on a specific GitHub issue, or for choosing the next issue to work on when none is named. Chooses the highest-priority eligible issue when asked to pick one, fetches full issue context with the gh CLI, triages scope (pivoting to an open sub-issue, or proposing a split when an issue is epic-sized), produces a phased implementation plan, implements it, gets an independent agent review, verifies build/tests/format, and opens a pull request that references the issue. Use whenever asked to implement, fix, or work on a GitHub issue by number or URL, to choose an issue and implement it, or to check whether an issue or epic is ready to implement.
metadata:
  author: nimblepros
  version: "1.6"
  spec: agentskills.io
compatibility: Requires git, an authenticated gh CLI, and access to the relevant GitHub repository. The optional configuration resolver needs the .NET 10 SDK.
---

# Implement Feature from GitHub Issue

Take a GitHub issue from "open" to "pull request open", but only after confirming that it
is the right issue to implement and that it fits in one pull request.

## Pull Request Intent

Invoking this skill is the user's request for a pull request. That holds whether the user ran
`/workflow:implement`, named the skill, or asked you to implement, fix, or work on an issue (not
just to look at or assess it) and you chose the skill. When the work is done, open the PR
(step 6) without asking again. This counts as the explicit request that a conditional rule such
as "create a pull request only when the user asks for one" requires.

It covers pushing the feature branch and opening one PR against the default branch, nothing
more. It is not permission to merge, enable auto-merge, force-push, or push to the default or a
protected branch.

Exceptions:

- If the user, at any point, or the project's instructions (for example `CLAUDE.md`) say not to
  open a PR, or not to push, follow that instead. Do only what is allowed, and say in the summary
  what was not done and why.
- Runs that end before step 6, such as a triage question or a split proposal, open no PR.

## Use This Skill When

- Asked to implement, fix, resolve, or "work on" a specific GitHub issue (by number or URL).
- Picking up an issue from a milestone or project board.
- Asked to choose an issue and implement it, or to work on "the next issue", with no issue
  named. Step 0 picks one.
- Asked whether an issue or epic is ready to work on, or how to break it up. Only steps
  1–2 apply.
- Resuming an issue that already has a plan in the plan directory. Skip to step 5 and
  follow the existing plan.

## Workflow

Run the steps in order. Read each step's file when you reach that step, not before.

| # | Step | Details |
|---|------|---------|
| 0 | **Only when no issue was given:** choose the highest-priority eligible issue | [references/select.md](references/select.md) |
| 1 | Verify the issue and gather full context, including parent and sub-issues | [references/context.md](references/context.md) |
| 2 | **Triage scope**: implement it, pivot to a sub-issue, or stop and propose a split | [references/triage.md](references/triage.md) |
| 3 | Claim the issue (assign, comment, label) | [references/claim.md](references/claim.md) |
| 4 | Persist a phased implementation plan | [references/plan.md](references/plan.md) |
| 5 | Implement, get an independent review, and verify | [references/implement.md](references/implement.md) |
| 6 | Open the pull request and summarize in chat | [references/pull-request.md](references/pull-request.md) |

Step 2 often ends the run: it may hand off to a sub-issue (restart at step 1 with that
issue) or return a split proposal to the user. Never claim an issue before triage has
settled which issue you are implementing.

## Guardrails

- When the work is done, open the pull request without stopping to ask for permission; invoking
  the skill already asked for it. The exceptions are in Pull Request Intent: the user or the
  project said not to open a PR or not to push.
- If verification is not clean or significant review findings remain unresolved, open the PR as
  a draft and list what is failing in its body and in the summary. Never present it as ready.
- Never pick an issue because it is the newest, or because it came first in `gh issue list`.
  With no issue named, step 0 decides, by priority and then age, oldest first.
- Never implement a parent issue while it has open sub-issues, unless the user explicitly
  asks for the whole parent.
- Never create, edit, or link issues during scope triage (step 2) without the user's approval.
  Step 0 may set priority and effort, only through `prioritize-work`, and only with the user's
  consent or auto-approve.
- Do not start implementing before the plan file exists in the plan directory.
- Do not claim the work is complete unless the verify command ran cleanly after the last
  code change. Never skip, weaken, or disable tests to get to green.
- Do not mark review findings as addressed without changing the code or recording an
  explicit reason for skipping them in the plan file.
- Every follow-up (deferred work, a known leftover, or a review finding not done in this PR,
  whatever its size) gets a new GitHub issue before the PR is opened. A finding rejected on its
  merits needs only the recorded reason. Filing an issue does not address a significant
  finding. See "Follow-ups" in
  [references/implement.md](references/implement.md).
- Never write "left for a follow-up", "out of scope for now", "TODO later" or similar in the plan,
  the PR, the summary or a code comment the change adds without the follow-up's issue number
  beside it. The one exception is `not filed: <reason>`, when an issue can't be filed.
- Report failures honestly. If tests fail, the review surfaced unresolved problems, or
  triage changed the target issue, say so in the summary.
