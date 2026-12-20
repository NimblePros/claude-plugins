---
title: "implement-feature"
description: "The end-to-end workflow for implementing a GitHub issue, from context gathering to PR"
summary: "Issue in, reviewed PR out"
date: 2026-08-13
weight: 20
---

> End-to-end workflow for implementing, fixing, or otherwise working on a GitHub issue, or for
> choosing the next issue when none is named. Fetches full issue context with the gh CLI, triages
> scope (pivoting to an open sub-issue, or proposing a split when an issue is epic-sized),
> produces a phased implementation plan, implements it, gets an independent agent review, verifies
> build/tests/format, and opens a pull request that references the issue.

Invoke with `/workflow:implement <issue-number-or-url>`, or with no argument to let it choose
the issue.

You don't have to name the skill. Any request to do the work a GitHub issue describes should
start it, for example:

- "implement issue 123" or "implement #123"
- "fix #123" or "fix bug 45"
- "complete issue 123" or "finish #123"
- an issue URL with "implement this"

It won't start when you only ask to read, summarize, comment on, label or prioritize an issue, for
a pull request's review feedback, or for a bug tracked outside GitHub.

## What it covers

The plugin's flagship loop:

0. **Choose the issue** (only when none is given): asked to "choose an issue and implement it",
   or run as `/workflow:implement` with no argument, it picks the most important issue nobody
   else is working on, not the newest one.
   - It detects the repo's priority convention the way
     [prioritize-work]({{< ref "prioritize-work" >}}) does.
   - **Eligible** issues are unassigned and have no open blockers and no open pull request.
     They don't carry `agent-assigned`, `needs-info`, `duplicate`, `wontfix`, `invalid` or
     `question`, and they have no open sub-issues. A parent's sub-issues compete on their own.
     A sub-issue with no priority takes its parent's, but not if someone claimed the parent.
   - **Ranking:** priority (highest first, untriaged last), then milestone due date, then effort
     (lowest first), then age (**oldest first**).
   - If untriaged issues could outrank the pick (nothing eligible has a priority above the lowest
     level), it offers to triage up to five of them. Under auto-approve (`triageAutoApply`) it
     triages them without asking, then ranks again. Under auto-approve, an issue from someone
     outside the repository's members and collaborators can't be promoted by its own text in
     the same run.
   - It never asks you to set up a priority convention. With none in use, it ranks by
     milestone and age.
   - Just before claiming, it checks again that nobody else has claimed the issue. If someone
     has, it takes the next one.
   - It announces the pick with a one-line reason, such as "Picked #7: Urgent, oldest
     eligible", and carries on at step 1.
1. **Gather context exhaustively**: `gh issue view` with all fields, *every* comment, referenced
   screenshots and attachments (they often contain the real acceptance criteria), and every
   linked issue and PR. A GraphQL query also fetches the issue's parent and sub-issues.
2. **Triage scope**: before claiming anything, decide which issue to implement.
   - **Open sub-issues**: pivot to the first eligible one (open, unassigned, and not
     blocked), and restart the workflow on it. The PR then says `Fixes #child` and
     `Relates to #parent`.
   - **Too big for one PR**: stop before branching and propose a split, with titles, scope,
     acceptance criteria, and order. After you approve, it creates the sub-issues, links them
     to the parent natively, and starts on the first.
   - **Fits**: carry on.
3. **Claim**: self-assign, comment with the plan path, and add the `agent-assigned` label.
4. **Plan before code**: persist a phased plan at
   `<plansDir>/YYYY-MM-DD-issue-NNN-slug.md` before writing anything. Resuming an issue that
   already has a plan skips straight to implementation.
5. **Implement, review, verify**: work on a feature branch (never `main`) and write the tests
   the plan calls for. A separate review agent with fresh context checks the change, and all
   significant findings get addressed. Build, tests, and formatting must be clean.
   - **Every follow-up becomes an issue.** Deferred work, a known leftover, or a review finding
     not done in the PR gets a new GitHub issue before the PR opens, however small. Its body
     starts with "Follow-up from #NNN" and has its own scope and acceptance criteria, because
     plans and PR bodies are not revisited. When it fits the scope of the implemented issue's
     open parent, it becomes a sub-issue of that parent. The plan keeps the reasoning and cites
     the issue number. A finding rejected on its merits needs only the recorded reason, and filing
     an issue never counts as fixing a significant finding. Existing issues are reused rather than
     duplicated, and an unfixed security finding on a public repository is reported privately
     instead.
   - Deferral wording such as "left for a follow-up" never appears in the plan, the PR, the
     summary or a code comment without an issue number, except as `not filed: <reason>` when an
     issue can't be filed (for example, you or the project don't allow creating issues).
6. **Open the PR and summarize**: `gh pr create` with `Fixes #NNN` and a list of follow-up
   issues (each then gets the PR number), then a chat summary that includes the triage outcome
   and the follow-up issue numbers. Invoking the skill, by the slash command or by asking Claude to
   implement an issue, is your request for this PR, so Claude opens it without asking again, even
   where the environment allows PRs only when the user asks for one. It never merges or pushes
   to the default branch. To get a pushed branch and no PR, say so (for example "just push the
   branch"); a project instruction not to open PRs is respected too. If checks are still failing,
   the PR is opened as a draft that lists the failures. Triage-only runs and split proposals open
   no PR.

The skill uses progressive disclosure. `SKILL.md` holds only the step list and guardrails, and
the agent reads each step's file under `references/` when it reaches that step. A triage-only
run, such as "is #42 ready to work on?", never loads the implementation details.

Its guardrails are worth quoting: "Never skip, weaken, or disable tests to get to green" and
"Report failures honestly."

## Cross-references

Step 5's independent review is exactly what the [review]({{< ref "review" >}}) skill provides.
The plan format parallels [feature-specification]({{< ref "feature-specification" >}}) (but plans
live in `.claude/plans/`, specs in `.claude/specs/`). The skill directs Claude to load any
relevant domain skills during implementation — e.g.
[test-authoring]({{< ref "/dotnet-testing/test-authoring" >}}) from `dotnet-testing` on a
.NET project. Its verification examples reference a .NET build/format harness; substitute your
own stack's equivalent. Requires `git` and an authenticated `gh`. Also triggers whenever you ask Claude to implement
or fix an issue by number or URL without the slash command.
