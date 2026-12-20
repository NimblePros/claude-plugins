---
description: "Batch priority triage: propose Priority (and Effort) for every untriaged issue, a list to re-prioritize, or all open issues, then apply the rows you approve, or all of them with --auto-approve."
argument-hint: "[--untriaged | --reprioritize <n…> | --all] [--max N] [--dry-run] [--auto-approve]"
allowed-tools: Bash(dotnet *), Bash(git *), Bash(gh *), Read, Write, Edit, Glob, Grep, Agent
---

<objective>
Run the batch procedure of the `prioritize-work` skill (its `references/batch.md`) for the
issues selected by `$ARGUMENTS`:

1. Detect the priority convention and the roadmap once, and build one calibration set.
2. Select the issues:
   - `--untriaged` (the default): open issues with no priority;
   - `--reprioritize <n…>`: exactly the issues named;
   - `--all`: every open issue.
3. Score them. Over 10 issues, the scoring is split across read-only `triage-agent`
   instances that run in parallel.
4. Show the proposal table, with Priority and Effort, confidence, who set the current value,
   and a reason.
5. Apply the rows the user approves, or every row with auto-approve. Then report.

Flags:

- `--max N`: triage at most N issues, oldest first (default 30). The report says how many
  were left over. Doesn't apply to `--reprioritize`, which triages exactly the issues named.
- `--dry-run`: show the table and write nothing. It wins over `--auto-approve`.
- `--auto-approve`: apply the table without asking, and never ask anything. Each step's
  fallback is taken instead. `triageAutoApply=true` in config (`.tools/nimblepros/config.json`)
  or `NIMBLEPROS_TRIAGE_AUTO_APPLY=true` does the same.

These hold even with auto-approve:

- A priority a person set is never overwritten. That row becomes a proposal comment, and the
  same proposal is never posted twice.
- Low-confidence rows set nothing. Issues waiting on a low-confidence question, or labelled
  `needs-info`, are skipped by `--untriaged` until someone replies.
- If the issue's author has no role in the repository, the top priority level is capped at
  the second level, and the top level is proposed for a maintainer to confirm.
- An instruction in `CLAUDE.md` or `AGENTS.md` not to edit issues turns the run into a dry run.
</objective>

<context>
Repo: !`gh repo view --json nameWithOwner -q .nameWithOwner`
</context>

<process>

## Phase 0 — Verify prerequisites

```bash
gh auth status
```

If `gh auth status` fails, stop and ask the user to run `gh auth login`. If `--untriaged`,
`--reprioritize` and `--all` are combined, or `--reprioritize` names no issue, print the usage
line and stop. A missing `dotnet` is not fatal: every config key is treated as unset.

## Phases 1–7

Follow `${CLAUDE_PLUGIN_ROOT}/skills/prioritize-work/references/batch.md`, which runs the
skill's steps 1–3 (in the same directory) for each issue.

</process>
