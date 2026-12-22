---
title: "choose-issue"
description: "Choose the next GitHub issue to work on: Urgent work first, then finish what's started, then new work"
summary: "/workflow:choose-issue — what should be worked on next, and why"
date: 2026-12-21
weight: 18
---

> Chooses the next GitHub issue to work on when none is named. Ranks every open, unclaimed issue
> in the repository and explains the pick. Read-only by default.

Run `/workflow:choose-issue` to see the top five candidates with the reason for each, and the
issues that were left out and why. Nothing on GitHub changes. Run
`/workflow:choose-issue --implement`, or `/workflow:implement` with no issue, to start work on
the pick: [implement-feature]({{< ref "implement-feature" >}}) uses this skill as its step 0, so
both pick the same issue.

## Which issues are eligible

An issue is a candidate when nobody is working on it:

- it has no assignees, no open blocker, and no open pull request that will close it;
- it doesn't carry `agent-assigned`, `needs-info`, `duplicate`, `wontfix`, `invalid` or
  `question`;
- it has no open sub-issues (a parent's sub-issues compete on their own), and its parent isn't
  claimed by someone else.

## How it ranks

It reads the repository's priority convention the way
[prioritize-work]({{< ref "prioritize-work" >}}) does. Each issue gets an **effective priority**:
the highest of its own priority, its parent's (when it has none of its own), and the priority of
any open issue it blocks, up to three steps away. An issue that blocks Urgent work is Urgent.

Then the issues go into three tiers:

1. **Urgent:** effective priority at the top level.
2. **Finish what's started:** sub-issues of a feature with at least one sub-issue already done.
   Work in progress delivers nothing until the whole feature ships, so these come before any new
   work that isn't urgent.
3. **New work:** everything else.

Inside a tier: effective priority, then (for started features) how close the feature is to done,
then milestone due date, then how many issues it unblocks, then effort (lowest first), then age
(**oldest first**).

With no priority convention, it still ranks by started work, milestone, what an issue unblocks,
and age, and says so. It never asks you to set one up.

## Untriaged issues

If untriaged issues could outrank the pick (nothing eligible has a priority above the lowest
level), the report names them and suggests triaging them first. When starting work, it offers to
triage up to five of them; with `triageAutoApply` on, it triages them without asking. An issue
from someone outside the repository's members and collaborators can't be promoted by its own
text in the same unattended run.

## Example

```text
Next: #31 choose-issue skill — finishes #20 (1 of 3 done).

| # | Issue | Title                         | Priority | Why here                  | Effort | Milestone |
|---|-------|-------------------------------|----------|---------------------------|--------|-----------|
| 1 | #31   | choose-issue skill and /wor…  | Medium   | finishes #20 (1 of 3 done)| Medium | —         |
| 2 | #26   | Keep dependencies current…    | Medium   | new work                  | High   | —         |

Excluded: #23 assigned to ardalis, open PR #29 · #20 has open sub-issues
```
