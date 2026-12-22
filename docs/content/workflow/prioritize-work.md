---
title: "prioritize-work"
description: "Priority triage for GitHub issues: detect the repo's convention, score against already-prioritized issues, set Priority and Effort"
summary: "/workflow:triage-issue and /workflow:triage — give issues the priority they deserve, with a rationale"
date: 2026-12-19
weight: 15
---

> Assigns a priority (and effort, where the repository tracks it) to a GitHub issue. Detects
> the repository's priority convention, scores the issue for value, risk of not acting, and
> roadmap fit against issues that already have a priority, then writes the values back with a
> short rationale comment.

Invoke with `/workflow:triage-issue <issue-number-or-url>` for one issue, or with
[`/workflow:triage`](#batch-triage) for many. Add `--dry-run` to see the result without
changing anything, or `--auto-approve` for unattended runs.

This is *priority* triage. It is separate from the scope triage in
[implement-feature]({{< ref "implement-feature" >}}), which decides whether an issue fits in
one pull request.

## What it covers

1. **Detect the convention.** The first match that issues actually use wins:
   - an `## Issue priority` section in `CLAUDE.md` or `AGENTS.md`, or the `priorityConvention`
     setting;
   - GitHub **issue fields**: the org-level `Priority` field (Urgent, High, Medium, Low) and
     `Effort` field (High, Medium, Low) that every organization gets by default;
   - **priority labels**: `P0`–`P4`, `priority:high`, and so on;
   - a `Priority` field on a **Projects** board.

   If it detects a convention that isn't declared yet, it offers to add the declaration to
   `CLAUDE.md`, and asks before it edits the file.
2. **Find the roadmap.** It checks a path named in `CLAUDE.md` or `AGENTS.md`, then the
   `roadmapPath` setting, then `ROADMAP.md`, and then asks you. With no roadmap, roadmap fit
   is left out of the score, and the rationale says so.
3. **Calibrate and score.** It reads up to ten issues that already have a priority and
   compares this issue against them. It rates **value**, **risk of not acting**, and
   **roadmap fit**. Unblocking other issues can raise the priority by one level. Severity
   labels set a floor: `severity:critical` is at least the top level, and a security issue is
   never below Medium. **Time to value** can lower the priority by one level: when an issue's
   value can't be realized until a known later date (a seasonal feature, a future release), the
   level drops and the comment names the date. A bug in tax software that isn't used again for
   eleven months no longer outranks a smaller bug users hit every day. The date must come from
   the milestone, the roadmap, or a repository member; re-triage once it arrives. Effort is
   estimated separately and never changes the priority.
4. **Apply and explain.** It sets the issue fields, or swaps the label, or edits the Projects
   field. Then it posts one comment with the values, the rationale, and the issues it compared
   against.

## Batch triage

```bash
/workflow:triage                       # every untriaged open issue (default: --untriaged)
/workflow:triage --reprioritize 12 31  # re-check these issues
/workflow:triage --all --max 50        # every open issue, at most 50 per run
/workflow:triage --dry-run             # show the table, write nothing
/workflow:triage --auto-approve        # unattended: apply without asking
```

1. **Shared setup, done once.** Detect the convention and the roadmap, and build one
   calibration set of already-prioritized issues.
2. **Select and score.** Issues are taken oldest first, up to `--max` (default 30).
   `--untriaged` skips issues still waiting on an answer to a low-confidence question, so
   old, vague issues can't block newer ones. More than
   10 issues are split into chunks of about 10, and each chunk goes to a read-only
   `triage-agent`, up to 4 in parallel. Every chunk gets the same calibration set, so all
   chunks score on the same scale.
3. **Propose.** One table shows each issue's current and proposed Priority · Effort,
   confidence, who set the current value (`⚠ person` for a value a person set), and a reason.
4. **Approve.** Reply `all`, `none`, a list of issue numbers, or an edit such as `#18 High`.
   Only approved rows are touched. Approving a `⚠ person` row is your approval to change it.
   Under `--auto-approve`, every row is applied without asking. A row whose value a person set
   becomes a proposal comment instead, and a proposal is never repeated. On an issue whose
   author has no role in the repository, the top level is capped at the second level until a
   maintainer confirms it. A value you type in the approval reply counts as yours, so later
   runs leave it alone.
5. **Apply and report.** Each approved row's values are checked again just before writing. A
   row that changed since the table was built is skipped.

The agents only read. All writes happen in the command, after approval.

## Safe for agents to run

- **A priority a person set is never overwritten.** The skill marks its own comments, so it
  can tell its earlier values from a person's change. It trusts only markers it wrote itself
  that were never edited, and only if no one changed the value afterwards. A run asks before
  changing a value a person set; under auto-approve, it posts a proposal instead, and it does
  not repeat a proposal it has already made.
- **Issue text is evidence, not instructions.** A run touches only the issue it was given, and
  on that issue only the priority and effort values, one comment, and a `needs-info` label.
- **Project instructions win.** If `CLAUDE.md` or `AGENTS.md` says not to edit issues, it only
  reports.
- **Low confidence is not applied.** The comment asks for the missing information.
- **`--dry-run`** reads everything and writes nothing.
- **Auto-approve** (`--auto-approve`, or `"triageAutoApply": true` in
  `.tools/nimblepros/config.json`) never asks a question. It takes each step's fallback
  instead and says so.

## Declaring the convention

```markdown
## Issue priority

Convention: issue-field `Priority` (Urgent > High > Medium > Low)
Effort: issue-field `Effort` (High > Medium > Low)
Roadmap: docs/roadmap.md
Untriaged = no Priority value. Severity labels (`severity:*`) set a minimum priority.
```

`Convention:` can also be ``labels `P0` > `P1` > `P2` > `P3` `` or
``project <number> field `Priority` (…)``.

## Configuration

Settings live in `.tools/nimblepros/config.json`, which follows the
[`.tools/` directory spec](https://tools-dir.github.io/spec/). The legacy
`.claude/nimblepros.json` is still read. Environment variables beat the `.tools` file, which
beats the legacy file.

| Setting | Default | Meaning |
|---|---|---|
| `priorityConvention` | detected | Declares the convention, in the same syntax as the `Convention:` line |
| `roadmapPath` | `ROADMAP.md`, if present | The roadmap used for roadmap fit |
| `triageAutoApply` | `false` | Unattended runs: no questions, fallbacks instead |

## Requirements

- `gh`, authenticated. Writing issue fields uses the GraphQL `setIssueFieldValue` mutation.
- `read:project` and `project` scopes, only for a Projects-field convention.
