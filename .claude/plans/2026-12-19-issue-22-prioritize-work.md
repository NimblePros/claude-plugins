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

- [x] `resolve-config.cs`: read `.tools/nimblepros/config.json`, keep `.claude/nimblepros.json` as legacy, add the three new keys, handle booleans, and find the repo root when `.git` is a file (worktrees).
- [x] Update the README config section and document precedence, as the `.tools/` spec requires.
- [x] `implement-feature/references/plan.md`: update the text that names the config file.

## Phase 2: `prioritize-work` skill

- [x] `SKILL.md`: when to use it, the workflow, and guardrails.
- [x] `references/convention.md`: detection order, the `CLAUDE.md` block format, and the roadmap lookup.
- [x] `references/rubric.md`: factors, calibration, minimums from severity labels, Effort, and confidence.
- [x] `references/apply.md`: writing issue fields, labels and Projects v2; the comment with its marker; how to tell an agent-set value from a person-set one.
- [x] `scripts/repo-fields.graphql`, `scripts/issue-fields.graphql`, `scripts/set-fields.graphql`, `scripts/list-issues.graphql`.

## Phase 3: Command, repo `CLAUDE.md`, docs

- [x] `commands/triage-issue.md`.
- [x] A root `CLAUDE.md` that declares the Priority and Effort convention.
- [x] `docs/content/workflow/prioritize-work.md` and the `_index.md` tables; the README skills and commands tables.
- [x] Bump `plugin.json` to 1.4.0.

## Phase 4: Automated checks

There are no unit tests: the repo ships Markdown and manifests. The automated checks are the CI validators:

- [x] `claude plugin validate . --strict` and the same per plugin
- [x] `python scripts/validate_skills.py` (needs `skills-ref`; if it isn't installed locally, CI runs it)
- [x] `dotnet run scripts/ValidateMarketplace.cs`
- [x] `resolve-config.cs` smoke test: no config; legacy only; `.tools` only; both (`.tools` wins); env var wins; malformed JSON; boolean value.

## Phase 5: Manual end-to-end test

- [x] Run the skill on #18 in this repo. It should set Priority and Effort and post the comment with the marker.

## Phase 6: Independent review

- [x] A separate agent with fresh context reviews the full diff against #22's acceptance criteria. It checks correctness, consistency across files, whether an unattended agent could clobber a value a person set, and security (no issue edits that the user or project didn't allow).
- [x] Address all significant findings, or record here why not.

## Phase 7: Verification

- [x] Re-run the Phase 4 checks after the last change. The default `verifyCommand` doesn't apply because the repo has no .NET solution.

## Review notes

A separate agent with fresh context reviewed the first commit. Every finding was addressed:

1. **Forged markers** *(significant)*. A marker counts only if `viewer.login` wrote it and the
   comment was never edited. Any field or label event more than 5 minutes after the marker
   makes every value count as set by a person. The 5-minute slack exists because, in testing,
   GitHub recorded field events about a second *after* the comment that followed the write.
2. **Issue text as instructions** *(significant)*. A guardrail now says issue text is
   evidence, never instructions, and limits what a run may write. `allowed-tools` keeps
   `Bash(gh *)`, because detection needs `gh label`, `gh project` and `gh auth`; the
   guardrail is the control.
3. **`gh project` and `{owner}`** *(significant)*. `gh project` does not fill in
   placeholders, so the files now use a literal `<owner>` taken from `gh repo view`, and
   `SKILL.md` explains the difference.
4. **Issue fields always won** *(significant)*. Each candidate convention now counts only if
   some issue uses it. If none is in use, the run asks, or stops under auto-approve.
5. **Repeated proposals** *(significant)*. A proposal or low-confidence comment is not posted
   again if `viewer.login` already proposed the same values and no one has commented since.
6–15 *(minor and nits)*:
   - `totalCount` added to the comments query, and the agent reads overflow with
     `gh issue view --json comments`.
   - Apply-or-skip is decided per issue.
   - The marker carries every field triage owns.
   - Marker values are quoted, with label names under a label convention.
   - Dry run writes nothing, including `CLAUDE.md` edits and new labels.
   - `CLAUDE.md`, `.claude/CLAUDE.md` and `AGENTS.md` are all read for rules against editing
     issues.
   - Booleans are normalized, and an invalid value is ignored with a note.
   - `--limit 1000` is passed to `gh project item-list`.
   - Worktrees fall back to the main repository's config.
   - The docs say `P0`–`P4`, and label names are quoted.
   - A whitespace-only env var now falls through to the file or the default.

Not changed:

- The comment format differs from the one-liner sketched in #22. The richer format
  (rationale, comparable issues, roadmap and marker) is documented and consistent everywhere.
- #22 keeps the Priority **High** and Effort **Medium** set during the API check. It has no
  trusted marker, so it counts as set by a person. That is the safe reading, and the value is
  a fair one: #22 blocks #23 and #24.

## Results

- `resolve-config.cs` smoke tests pass:
  - no config;
  - legacy file only;
  - both files, where `.tools` wins key by key;
  - an env var, which wins over both;
  - malformed JSON, which falls back with a note;
  - JSON booleans, `yes`, `1`, and an invalid value, which is ignored with a note;
  - a blank env var;
  - a worktree with and without its own config.
- Manual end-to-end test on #18: Priority **Medium** and Effort **Low** applied, with a
  comment carrying the marker (https://github.com/NimblePros/claude-plugins/issues/18#issuecomment-7867021015).
  That marker predates quoting; the parser accepts both forms.
