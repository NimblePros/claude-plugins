---
description: "Implement a GitHub issue end-to-end (or choose the next one with choose-issue): fetch context, triage scope, plan, implement, review, and open a PR."
argument-hint: [issue-number-or-url]
allowed-tools: Bash(dotnet *), Bash(git *), Bash(gh *), Write, Edit, Read, Glob
---

<objective>
Execute the `implement-feature` skill for the GitHub issue identified by `$ARGUMENTS`:

0. If `$ARGUMENTS` has no issue number or URL, choose the issue with the `choose-issue` skill (step 0 of the
   skill) and announce the pick.

1. Fetch full issue context, including comments, attachments, the parent issue, and sub-issues.
2. Triage scope. If the issue has open sub-issues, pivot to the first eligible one. If it is
   too big for one PR, stop and propose a split.
3. Create a phased implementation plan in the plan directory.
4. Implement, test, and independently review the changes.
5. Verify build, tests, and formatting are clean.
6. Open a pull request that closes the issue.

Running this command is the user's request for that pull request: open it when the work is
done, without asking again, unless the user or the project's instructions say not to (see the
skill's Pull Request Intent section).

The issue you implement may differ from `$ARGUMENTS`. A run may also end at step 2 with a
split proposal instead of a pull request.

`$ARGUMENTS` is optional. If given, it is an issue number (e.g. `42` or `#42`) or a full
GitHub issue URL. Anything else, such as "pick the next one", counts as no issue given.
</objective>

<context>
Current branch: !`git branch --show-current`
Repo: !`gh repo view --json nameWithOwner -q .nameWithOwner`
</context>

<process>

## Phase 0 — Verify prerequisites

```bash
dotnet --version
git --version
gh auth status
```

`dotnet` and `git` are hard requirements — stop if either is missing.
If `gh auth status` fails, stop and ask the user to run `gh auth login`.
If `$ARGUMENTS` has no issue number or URL, start with step 0 of the skill (choose the
issue).

---

## Phases 1–6

Follow the `implement-feature` skill.

</process>
