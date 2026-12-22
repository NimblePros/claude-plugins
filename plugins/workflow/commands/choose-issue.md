---
description: "Choose the next GitHub issue to work on: Urgent first, then finish started features, then new work. Read-only unless --implement."
argument-hint: "[--implement]"
allowed-tools: Bash(dotnet *), Bash(git *), Bash(gh *), Read, Glob, Grep, Write, Edit
---

<objective>
Recommend the next issue to work on in this repository, using the `choose-issue` skill.

- With no arguments: **report mode**. Rank the open, unclaimed issues and show the top 5 with the
  deciding reason for each, the untriaged issues that could outrank the pick, and the excluded
  issues with why. Change nothing: no triage, claims, labels, or comments.
- With `--implement`: hand off to the `implement-feature` skill with no issue named. Its step 0
  runs this same selection in pick mode, then implements the pick and opens a pull request. That
  counts as the user's request for the pull request, as `/workflow:implement` does.

Any other text in `$ARGUMENTS` is ignored; say so.

`Write` and `Edit` are allowed only for the `--implement` path. Report mode uses neither.
</objective>

<context>
Repo: !`gh repo view --json nameWithOwner -q .nameWithOwner`
</context>

<process>

Check `gh auth status`. If it fails, stop and ask the user to run `gh auth login`.

If `$ARGUMENTS` contains `--implement`, run Phase 0 (prerequisites) of
`${CLAUDE_PLUGIN_ROOT}/commands/implement.md`, then follow the `implement-feature` skill as if run
with `/workflow:implement` and no issue. Stop reading here.

Otherwise:

1. Follow `${CLAUDE_PLUGIN_ROOT}/skills/choose-issue/SKILL.md` in report mode, and its
   `references/select.md`.
2. Print the report as the skill describes, and offer `/workflow:choose-issue --implement` or
   `/workflow:implement <number>`. Do not start work.

</process>
