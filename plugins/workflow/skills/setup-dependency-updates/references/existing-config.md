# Existing configuration

Never replace a repository's update configuration. Propose a merge, show it as a diff, and
change only what is missing. The examples of the target shape are
[dependabot.example.yml](dependabot.example.yml) and
[dependabot-automerge.example.yml](dependabot-automerge.example.yml).

## An existing `dependabot.yml`

Read the file, then propose only these additions:

- **Missing ecosystems:** an `updates` entry for each ecosystem in the inspection whose
  `alreadyConfigured` is false, in the same shape the script renders.
- **Missing groups:** for an entry with no `groups`, add the routine group (`minor` and `patch` at
  level `minor`, `patch` alone at level `patch`). An entry whose groups already include update
  types above the level is a policy conflict: point it out, and propose narrowing that group's
  `update-types`.
- **Missing directories:** a manifest directory the inspection found that no entry covers (by
  `directory`, `directories`, or a glob in them) can be added to that entry.

Leave everything else alone: schedules, registries, `ignore` rules, labels, reviewers, and the
order of entries. If the file can't be parsed, show what is missing and let the user edit it.

## Renovate

Renovate has its own grouping and automerge, so the Action isn't installed. Propose the
equivalent `packageRules` for the repository's Renovate file, at level `minor`. The rule groups
routine updates into one PR per package manager, like the Dependabot configuration:

```json
{
  "packageRules": [
    {
      "matchUpdateTypes": ["minor", "patch"],
      "groupName": "{{manager}} minor and patch",
      "additionalBranchPrefix": "{{manager}}-",
      "automerge": true
    }
  ]
}
```

At level `patch`, use `["patch"]` and the group name `{{manager}} patch`. Renovate already opens
major updates as separate PRs. Merge the rule into an existing `packageRules` array, and point
out any existing rule that sets `automerge` for updates above the level.

**Leave out `"automerge": true` unless `requiredChecks.status` is `present`.** Renovate's
automerge uses GitHub's own auto-merge by default, which merges immediately when the branch
requires no checks. Without required checks, propose the grouping rule alone, and tell the user
to add required checks and run the setup again for automerge.

## An existing auto-merge workflow

When `existing.autoMergeWorkflows` lists one, don't add a second. Read it, and say whether it
merges updates above the level, runs on `pull_request_target`, or skips a required-checks guard.
Propose replacing it with the caller only if the user asks.
