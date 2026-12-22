---
description: "Set up Dependabot and auto-merge of routine dependency updates in this repo: inspect, show the plan, ask, then open a PR."
allowed-tools: Bash(dotnet *), Bash(git *), Bash(gh *), Read, Glob, Grep, Write, Edit
---

<objective>
Install automated dependency updates into the current repository using the
`setup-dependency-updates` skill: a `.github/dependabot.yml` that groups routine updates, and a
caller workflow for the shared auto-merge Action when the default branch requires status checks.

Nothing is written before the user approves the plan, and the change arrives as a pull request.
Any text in `$ARGUMENTS` is ignored; say so.
</objective>

<context>
Repo: !`gh repo view --json nameWithOwner,defaultBranchRef -q '.nameWithOwner + " (default branch: " + .defaultBranchRef.name + ")"'`
</context>

<process>

Check `gh auth status`. If it fails, stop and ask the user to run `gh auth login`.

Follow `${CLAUDE_PLUGIN_ROOT}/skills/setup-dependency-updates/SKILL.md` from step 1 to step 5.

</process>
