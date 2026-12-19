# Issue 22 — priority convention detection, `prioritize-work` skill, and `/workflow:triage-issue`

**GitHub Issue**: [#22](https://github.com/NimblePros/claude-plugins/issues/22) · **Parent**: [#19](https://github.com/NimblePros/claude-plugins/issues/19)
(plan comment: https://github.com/NimblePros/claude-plugins/issues/19#issuecomment-7855603965)

## Overview

This adds the base for priority triage in the `workflow` plugin:

- detect the repo's priority convention;
- a `prioritize-work` skill that scores an issue and writes Priority and Effort back;
- the `/workflow:triage-issue` command;
- plugin config at `.tools/nimblepros/config.json`, which follows the `.tools/` spec.

Batch triage (#23) and priority-aware selection (#24) build on this.

## API check (done before the plan)

- **Read:** `repository.issueFields` (or `organization.issueFields`) returns field ids, option ids and each option's `priority` ordinal. `Issue.issueFieldValues` returns the current values. REST returns the same values as `issue_field_values` on the issue. None of these needs extra token scopes.
- **Write:** the GraphQL `setIssueFieldValue(input: {issueId, issueFields: [{fieldId, singleSelectOptionId}]})` sets several fields in one call. `deleteIssueFieldValue(issueId, fieldId)` clears one. Tested on #22: Priority High and Effort Medium.
- **`suggest: true` doesn't help.** The call returns success, but nothing shows up in values, events or the UI. Don't use it.
- **`rationale` and `confidence` don't help either.** They are accepted, but the values can't be read back. The rationale goes in a comment instead.
- **Events can't tell an agent from a person.** `issue_field_added` and `issue_field_changed` events carry the token owner as the actor, so an agent's write looks the same as the user's. To recognise its own writes, the skill puts a hidden marker in its triage comment: `<!-- nimblepros:triage priority=… effort=… -->`. A current value counts as agent-set only if it matches the latest marker. Any other value was set by a person.
- **Projects v2 fields need the `read:project` scope.** Keep that query separate and optional so it can't break the issue-field path.

## Assumptions

- The tool directory name is `nimblepros`, giving `.tools/nimblepros/config.json`. That's the name the plugin already uses (`nimblepros.json`, `NIMBLEPROS_*`), and `.tools/claude/` belongs to Claude Code.
- Precedence: env var > `.tools/nimblepros/config.json` > `.claude/nimblepros.json` (legacy) > default. Both files are read key by key, so a repo can migrate one key at a time.
- The config gets new keys: `priorityConvention` (free text, the same syntax as the `CLAUDE.md` block), `roadmapPath`, and `triageAutoApply` (default `false`). Boolean JSON values print as `true` or `false`.
- `triageAutoApply` matters for `/workflow:triage-issue` only when the run cannot ask the user, for example when it is scheduled. The command already applies by default, so for a single issue the flag only stops the command from asking questions (roadmap, convention).
- Version: workflow plugin 1.3.0 → 1.4.0. `prioritize-work` starts at metadata version 1.0.

## Phase 1: Config

- [ ] `resolve-config.cs`: read `.tools/nimblepros/config.json`, keep `.claude/nimblepros.json` as legacy, add the three new keys, handle booleans, and find the repo root when `.git` is a file (worktrees).
- [ ] Update the README config section and document precedence, as the `.tools/` spec requires.
- [ ] `implement-feature/references/plan.md`: update the text that names the config file.

## Phase 2: `prioritize-work` skill

- [ ] `SKILL.md`: when to use it, the workflow, and guardrails.
- [ ] `references/convention.md`: detection order, the `CLAUDE.md` block format, and the roadmap lookup.
- [ ] `references/rubric.md`: factors, calibration, minimums from severity labels, Effort, and confidence.
- [ ] `references/apply.md`: writing issue fields, labels and Projects v2; the comment with its marker; how to tell an agent-set value from a person-set one.
- [ ] `scripts/repo-fields.graphql`, `scripts/issue-fields.graphql`, `scripts/set-fields.graphql`, `scripts/list-issues.graphql`.

## Phase 3: Command, repo `CLAUDE.md`, docs

- [ ] `commands/triage-issue.md`.
- [ ] A root `CLAUDE.md` that declares the Priority and Effort convention.
- [ ] `docs/content/workflow/prioritize-work.md` and the `_index.md` tables; the README skills and commands tables.
- [ ] Bump `plugin.json` to 1.4.0.

## Phase 4: Automated checks

There are no unit tests: the repo ships Markdown and manifests. The automated checks are the CI validators:

- [ ] `claude plugin validate . --strict` and the same per plugin
- [ ] `python scripts/validate_skills.py` (needs `skills-ref`; if it isn't installed locally, CI runs it)
- [ ] `dotnet run scripts/ValidateMarketplace.cs`
- [ ] `resolve-config.cs` smoke test: no config; legacy only; `.tools` only; both (`.tools` wins); env var wins; malformed JSON; boolean value.

## Phase 5: Manual end-to-end test

- [ ] Run the skill on #18 in this repo. It should set Priority and Effort and post the comment with the marker.

## Phase 6: Independent review

- [ ] A separate agent with fresh context reviews the full diff against #22's acceptance criteria. It checks correctness, consistency across files, whether an unattended agent could clobber a value a person set, and security (no issue edits that the user or project didn't allow).
- [ ] Address all significant findings, or record here why not.

## Phase 7: Verification

- [ ] Re-run the Phase 4 checks after the last change. The default `verifyCommand` doesn't apply because the repo has no .NET solution.
