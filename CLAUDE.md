# NimblePros Claude Code plugins

A marketplace of Claude Code plugins under `plugins/`, cataloged in `.claude-plugin/marketplace.json`,
with a Hugo docs site under `docs/`. There is no application code: plugins are Markdown skills,
agents, and commands plus a few helper scripts.

## Checks

The CI validators (`.github/workflows/validate.yml`) are the automated tests:

```bash
claude plugin validate . --strict
for p in plugins/*/; do claude plugin validate "$p" --strict; done
python scripts/validate_skills.py
dotnet run scripts/ValidateMarketplace.cs
dotnet run scripts/CheckVersionBumps.cs --base main   # PRs only in CI
```

## Versioning

Installed copies of a plugin are offered an update only when the `version` in its
`.claude-plugin/plugin.json` changes. Any change under `plugins/<name>/` (other than its
`README.md`) needs a version bump in the same PR: patch for fixes, minor for new skills,
commands or agents, major for removals or renames.

## Issue priority

Convention: issue-field `Priority` (Urgent > High > Medium > Low)
Effort: issue-field `Effort` (High > Medium > Low)
Untriaged = no Priority value. Severity labels (`severity:*`) set a minimum priority.
