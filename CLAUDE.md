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
```

## Issue priority

Convention: issue-field `Priority` (Urgent > High > Medium > Low)
Effort: issue-field `Effort` (High > Medium > Low)
Untriaged = no Priority value. Severity labels (`severity:*`) set a minimum priority.
