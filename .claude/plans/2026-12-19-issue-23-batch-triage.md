# Issue 23 — batch triage and re-prioritization with optional auto-approve

**GitHub Issue**: [#23](https://github.com/NimblePros/claude-plugins/issues/23) · **Parent**: [#19](https://github.com/NimblePros/claude-plugins/issues/19) · builds on #22 (merged in #25)

## Overview

Add `/workflow:triage` for triaging many issues at once:

- every untriaged issue (the default);
- issues named for re-prioritization;
- every open issue.

The command shows a proposal table and applies the rows the user approves. With auto-approve,
it applies the table without asking. A new `triage-agent` scores chunks of issues in its own
context and in parallel.

## Design

- **Agents only read.** `triage-agent` scores issues and returns table rows. It never writes
  to GitHub or to files. The command writes, through `prioritize-work` step 3, which checks
  each issue's values again just before writing. That way, untrusted issue text never reaches
  a context whose job is to write. Agent `tools` can't limit Bash to some commands (Claude Code
  docs: only a settings deny rule can), so the read-only rule is an instruction.
- **Shared setup.** The command does step 1 of `prioritize-work` (convention and roadmap)
  once, and builds **one** calibration set. Every chunk gets the same convention, roadmap
  summary and calibration set, so all chunks score on the same scale.
- **Reusable procedure.** The batch procedure goes in `prioritize-work/references/batch.md`,
  not only in the command. #24 needs it to "run triage first" when auto-approve is on.
- **Explicit file paths.** The agent reads the skill's reference files through
  `${CLAUDE_PLUGIN_ROOT}`, which the docs say expands in agent content. I'm not using the
  `skills:` frontmatter field, because the docs don't say whether a plugin skill must be named
  with its namespace, and a wrong name could fail without any error.

## Assumptions

- **`--max N`** caps the number of issues a run triages (default 30, oldest first). An
  unattended run on a large backlog stays bounded, and the next run continues where it
  stopped. #23 doesn't ask for this; I added it because a scheduled run needs a bound.
- **Chunks** hold about 10 issues. Up to 4 agents run in parallel, and a run of 10 issues or
  fewer uses no agent at all.
- **Approval replies:**
  - `all` (or `yes`) or `none`;
  - a list of issue numbers;
  - edits such as `#18 High` or `#18 effort Low`.

  Approving a row whose value a person set counts as approval to change it (interactive runs
  only).
- **Version:** workflow plugin 1.6.0 → 1.7.0 (#27 took 1.6.0 while this was in progress); `prioritize-work` 1.0 → 1.1.

## Phase 1: Skill

- [ ] `prioritize-work/references/batch.md`: select issues, the shared setup, chunking and
      agents, the table, the approval gate, applying, and the final report.
- [ ] `prioritize-work/SKILL.md`: when to use it for batches, and a link to `batch.md`.

## Phase 2: Agent and command

- [ ] `agents/triage-agent.md`: a read-only scorer with a fixed row format.
- [ ] `commands/triage.md`: `--untriaged | --reprioritize <n…> | --all`, plus `--dry-run`,
      `--auto-approve` and `--max N`.

## Phase 3: Docs and version

- [ ] Plugin README (skills, commands and agents), the docs `prioritize-work` page (a batch
      section), and the docs `_index.md` tables.
- [ ] `plugin.json` 1.7.0; `prioritize-work` metadata 1.1.

## Phase 4: Automated checks

There are no unit tests in this repo. The CI validators are the automated checks:

- [ ] `claude plugin validate . --strict`, and the same for each plugin
- [ ] `python scripts/validate_skills.py`
- [ ] `dotnet run scripts/ValidateMarketplace.cs`

## Phase 5: Manual end-to-end test

- [ ] `/workflow:triage --dry-run` on this repo lists every untriaged open issue with proposed
      Priority and Effort, and changes nothing.
- [ ] Interactive approval of some rows applies only those rows. The user picks the rows.

## Phase 6: Independent review

- [ ] A separate agent with fresh context reviews the full diff against #23's acceptance
      criteria. It checks safety under auto-approve (overwriting a value a person set, asking
      questions, repeated comments) and consistency with `prioritize-work`.
- [ ] Address all significant findings, or record here why not.

## Phase 7: Verification

- [ ] Re-run the Phase 4 checks after the last change.
