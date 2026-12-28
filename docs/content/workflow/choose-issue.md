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
both pick the same issue. The one exception: when starting work it may triage untriaged issues
first (see below), and then rank again.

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
`severity:critical` and `severity:high` labels set a minimum, as they do in triage.

Then the issues go into three tiers:

1. **Urgent:** effective priority at the top level.
2. **Finish what's started:** sub-issues of a feature with at least one sub-issue already done.
   Work in progress delivers nothing until the whole feature ships, so these come before any new
   work that isn't urgent.
3. **New work:** everything else.

Inside a tier: started work first (in the Urgent tier), effective priority, then (for started features) how close the feature is to done,
then milestone due date, then how many issues it unblocks, then effort (lowest first), then age
(**oldest first**).

With no priority convention, it still ranks by started work, milestone, what an issue unblocks,
and age, and says so. It never asks you to set one up.

## Dependency work

Before ranking, it runs a read-only scan of the repository's dependency health, and problems
compete with issues as **dependency work**:

| Item | Ranked as |
|---|---|
| Open Dependabot alerts, grouped by package and manifest | Worst `critical` → the top level, `high` → the second, otherwise the middle |
| Routine bot PR (Dependabot or Renovate) with failing checks | The middle level |
| Routine bot PR that is **stale**: not failing, and not updated for more than `dependencyStalePrDays` days (default 14) | The lowest level |
| No Dependabot or Renovate configuration | The lowest level |

A critical alert ranks with Urgent issues. Everything else is new work, so a feature already
started still finishes first. An item that ties with an issue goes after it. With no priority
convention, items go after all new-work issues.

**Updates above the auto-update level** (every major version, by default) follow the
[dependency policy](https://github.com/NimblePros/claude-plugins/blob/main/plugins/workflow/references/dependency-policy.md):
each gets its own issue. A bot PR like that with no issue referencing it is listed under
"Dependency updates needing an issue". It isn't picked as work.

Nothing is filed or claimed silently. The report only lists. When starting work on a dependency
item, or filing a tracking issue for a major update, it asks first. With `triageAutoApply` on, it
files the issue without asking, with at most five tracking issues per run. Either way it then
works through that issue like any other. An advisory's description is never copied into an
issue or PR. Unless the repository is private, an issue for a security alert names only the
package, the manifest and the alert numbers.

A failing bot PR is fixed with a replacement PR from the default branch, so the bot keeps
managing its own branch. A failing **auto-merge** check isn't counted as a failing build: it
usually means "Allow auto-merge" is off or the default branch requires no status checks. The
report lists it once for the repository, under "Dependency setup problems", with the setting to
change and a reminder to re-run the failed jobs. It isn't picked as work. Renovate running as an ordinary user account, rather than the Renovate
app, isn't recognized as a bot.

A check that can't run is a one-line note, not an error. For example, the alerts API refuses
when Dependabot alerts are disabled or the token can't read them. The scan needs the .NET SDK,
as the configuration resolver does.

## Untriaged issues

If untriaged issues could outrank the pick (nothing eligible has a priority above the lowest
level), the report names them and suggests triaging them first. When starting work, it offers to
triage up to five of them; with `triageAutoApply` on, it triages them without asking. An issue
from someone outside the repository's members and collaborators can't be promoted by its own
text in the same unattended run.

## Example

A run on this repository while writing the skill, with seven open issues:

```text
Next: #26 Keep dependencies current — only eligible issue (Medium, new work).

| # | Issue | Title                                              | Priority | Why here | Effort |
|---|-------|----------------------------------------------------|----------|----------|--------|
| 1 | #26   | Keep dependencies current: bot PR auto-merge, dep… | Medium   | new work | High   |

Excluded:
- #19: has an open sub-issue (2 of 3 done)
- #20: has open sub-issues (0 of 3 done)
- #23: assigned; agent-assigned; open PR #29
- #31: assigned; agent-assigned
- #32, #33: blocked by #31
```
