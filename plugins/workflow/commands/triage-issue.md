---
description: "Prioritize one GitHub issue: detect the repo's priority convention, score the issue, set Priority (and Effort), and comment with the rationale."
argument-hint: <issue-number-or-url> [--auto-approve] [--dry-run]
allowed-tools: Bash(dotnet *), Bash(git *), Bash(gh *), Read, Write, Edit, Glob, Grep
---

<objective>
Execute the `prioritize-work` skill for the GitHub issue identified by `$ARGUMENTS`:

1. Detect the repository's priority convention, and find its roadmap.
2. Read the issue, calibrate against issues that already have a priority, and score it.
3. Set the priority (and effort, where the repository tracks it), then comment with the
   rationale.

Running this command is the user's request to **apply** the result. Set the values without
asking again, with these exceptions, which come from the skill's guardrails:

- A priority a person set is never overwritten without approval.
- Instructions in `CLAUDE.md` or `AGENTS.md` not to edit issues win.
- Low-confidence results are not applied.

Flags:

- `--dry-run` reports the proposed values and writes nothing anywhere: no fields, labels, or
  comments, and no edits to `CLAUDE.md` or `AGENTS.md`. It wins over `--auto-approve`.
- `--auto-approve` is for unattended runs: never ask the user anything, and take each step's
  fallback instead. `triageAutoApply=true` in config does the same.

`$ARGUMENTS` must start with an issue number (e.g. `42`) or a full GitHub issue URL.
</objective>

<context>
Repo: !`gh repo view --json nameWithOwner -q .nameWithOwner`
</context>

<process>

## Phase 0 — Verify prerequisites

```bash
gh auth status
```

If `gh auth status` fails, stop and ask the user to run `gh auth login`. If `$ARGUMENTS` has
no issue number or URL, print the usage line and stop. A missing `dotnet` is not fatal: the
skill then treats every config key as unset.

## Phases 1–3

Follow the `prioritize-work` skill. With `--dry-run`, run it as a dry run: it may read
anything, but at every step where it would write, report what it would have written.

</process>
