# Dependency policy

One rule, enforced in several places:

> **Updates above the auto-update level are always done in their own issue, never as a side
> effect of other work.** Updates at or below it are routine.

The **auto-update level** is `minor` by default: patch and minor updates are routine, and every
major-version update gets its own issue. A repository can lower it to `patch`, which makes minor
updates non-routine too. Major updates are never routine.

## Why

A major version can change behavior, drop APIs, or need code changes elsewhere. Bundled into a
feature, it hides inside an unrelated diff, gets reviewed as part of something else, and can't be
reverted on its own. In its own issue it gets triaged, planned, reviewed, and reverted on its own
terms.

## Where the level comes from

Highest first:

1. A `## Dependency policy` section in `CLAUDE.md`, `.claude/CLAUDE.md` or `AGENTS.md` at the
   repository root, with a line such as `Auto-update level: patch`.
2. `dependencyAutoUpdateLevel` from the configuration resolver
   (`dotnet "${CLAUDE_PLUGIN_ROOT}/scripts/resolve-config.cs"`): the `NIMBLEPROS_*` environment
   variable, then `.tools/nimblepros/config.json`, then `.claude/nimblepros.json`.
3. `minor`.

Accept only `patch` or `minor`. Anything else is a mistake: use `minor` and say so.

## Deciding an update's level

Compare the old and new versions component by component (`major.minor.patch`, ignoring any
leading `v`). The first numeric component that differs sets the level. When either version can't
be read this way, treat the update as **non-routine**. Some details:

- Range operators such as `^`, `~` and `>=` are ignored: `^1.2.0` → `^1.3.0` is a minor update.
- A commit SHA or a date can't be compared, so it counts as non-routine.
- Two exceptions are routine: a digest pin moving to a newer digest, and Renovate's lock file
  maintenance, which refreshes lock files within the ranges already allowed.
- A grouped update is as high as its highest member.

## Where it is enforced

| Where | How |
|---|---|
| `implement-feature` | Never bump a dependency above the auto-update level as part of an issue. If the work seems to need one, stop that part and file an issue for the update instead (as a follow-up), or do it only when the issue itself is that update. |
| `choose-issue` | Bot PRs above the level are never picked as routine dependency work. Each one needs a tracking issue; selection reports any that lack one, and files it only with the user's consent or auto-approve. |
| Auto-merge automation | Never merges a bot PR above the level. Repository automation (for example a GitHub Action, or Renovate's `automerge`) should be configured with the same level. `/workflow:setup-dependency-updates` installs it that way. |
