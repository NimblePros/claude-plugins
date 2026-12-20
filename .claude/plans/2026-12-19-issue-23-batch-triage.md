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
- **Version:** workflow plugin 1.8.0 → 1.9.0 (#27, #28, #30 and #34 took 1.6.0 through 1.8.0 while this was in progress); `prioritize-work` 1.0 → 1.1.

## Phase 1: Skill

- [x] `prioritize-work/references/batch.md`: select issues, the shared setup, chunking and
      agents, the table, the approval gate, applying, and the final report.
- [x] `prioritize-work/SKILL.md`: when to use it for batches, and a link to `batch.md`.

## Phase 2: Agent and command

- [x] `agents/triage-agent.md`: a read-only scorer with a fixed row format.
- [x] `commands/triage.md`: `--untriaged | --reprioritize <n…> | --all`, plus `--dry-run`,
      `--auto-approve` and `--max N`.

## Phase 3: Docs and version

- [x] Plugin README (skills, commands and agents), the docs `prioritize-work` page (a batch
      section), and the docs `_index.md` tables.
- [x] `plugin.json` 1.9.0; `prioritize-work` metadata 1.1.

## Phase 4: Automated checks

There are no unit tests in this repo. The CI validators are the automated checks:

- [x] `claude plugin validate . --strict`, and the same for each plugin
- [x] `python scripts/validate_skills.py`
- [x] `dotnet run scripts/ValidateMarketplace.cs`

## Phase 5: Manual end-to-end test

- [x] `/workflow:triage --dry-run` on this repo lists every untriaged open issue with proposed
      Priority and Effort, and changes nothing.
- [x] Interactive approval of some rows applies only those rows. The user picks the rows.

## Phase 6: Independent review

- [x] A separate agent with fresh context reviews the full diff against #23's acceptance
      criteria. It checks safety under auto-approve (overwriting a value a person set, asking
      questions, repeated comments) and consistency with `prioritize-work`.
- [x] Address all significant findings, or record here why not.

## Phase 7: Verification

- [x] Re-run the Phase 4 checks after the last change.

## Manual end-to-end test (2026-12-19/20)

- **Dry run:**
  - The open untriaged issues were #19, #20, #21, #23 and #24.
  - The convention came from `CLAUDE.md`, there was no roadmap, and the calibration set was
    #18 (Medium · Low) and #22 (High · Medium).
  - One agent built from `triage-agent.md` scored all five. The plugin path was filled in by
    hand, because the installed plugin is the cached v1.2.0.
  - Every row was valid, and a check afterwards showed no field values or comments changed.
  - The agent's reasons ran to several sentences, so the agent file now caps them at 30 words.
- **Approval:**
  - The table was first sent separately from the approval question, and the user couldn't see
    it. `batch.md` now requires the table to be in the same message as the question.
  - Asked again with the table included, the user approved **#24 and #21 only**.
- **Apply:**
  - Both approved rows were skipped as **changed since proposal**. Between the dry run and the
    approval, another session had triaged all five issues and claimed #24, whose #27 then
    merged.
  - The re-check did its job: nothing was overwritten, and #19, #20 and #23 were untouched.
  - Applying a subset of rows was therefore checked as "only approved rows are considered".
    No write happened this time; the write path itself was already proven in #22.
- **Concurrent work:** #27, #28, #30 and #34 bumped the plugin through 1.8.0 while this was
  in progress, so this change bumps to 1.9.0.

## Review notes

A separate agent with fresh context reviewed the change. All findings were addressed:

1. **A value the user chose could later be overwritten** *(significant)*. Values the user picks
   in an approval reply now count as set by a person. They are left out of the marker, and the
   comment says who chose them.
2. **Issue text could forge a marker through the agent's Reason** *(significant)*. Changes:
   - Comments are now written in plain words: no `<`, `>`, backticks, `@` or URLs, and only
     calibration-set issues are cited.
   - Agent reasons are treated as drafts and rewritten.
   - A marker is trusted only if it appears once and on the comment's last line.
   - **Set by** is always worked out by the command, never taken from the agent.
3. **An outsider's issue could be auto-set to the top level** *(significant)*. Under
   auto-approve, if the author is not `OWNER`, `MEMBER` or `COLLABORATOR`, the top level is
   capped at the second level and proposed for a maintainer. `authorAssociation` is added to
   both queries.
4. **Old low-confidence issues filled every unattended run** *(significant)*. `--untriaged`
   now skips issues whose last comment is a low-confidence triage question, and issues
   labelled `needs-info`. The report counts them.

Minor findings:

- A row approved in the table isn't asked about again.
- **Set by** is reported per field (`⚠ person (Effort)`).
- Low-confidence rows with `—` pass the row check.
- Chunks are evened out (`ceil(n/10)`) and run in waves of 4.
- A small batch uses the shared calibration set, and an issue is never its own comparable.
- Approval replies are validated against the table and the convention.
- A "not without asking" rule is now handled the same way everywhere.
- `--max` doesn't cap `--reprioritize`, and the dry-run cap is documented.
- A comment that fails to post after the values were written is reported.
- A comment that both applies and proposes carries a proposal marker, so the proposal isn't
  repeated.
- The command references `batch.md` by its full plugin path.
- `|` in titles is replaced.
- The report has a status for every outcome.

Not changed:

- **Dry run is still capped by `--max`.** #23's first acceptance criterion says the dry run
  lists every untriaged issue. That holds on this repo; on a large backlog, an uncapped dry run
  would score hundreds of issues. The cap and the count of the rest are documented.
- **The dedupe check is not atomic across two runs at the same moment.** Two runs at once could
  both post a proposal. That's rare, harmless, and can't be prevented with comments alone.
