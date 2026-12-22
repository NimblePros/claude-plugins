# Batch triage — many issues at once

Use this procedure for more than one issue: every untriaged issue, a list to re-prioritize, or
every open issue. It runs the same three steps as a single issue. The shared work is done once,
and the scoring is split across `triage-agent` instances.

Here **you** means the command or skill running the batch. You do all the writing. The
`triage-agent` instances only read and score. `<skill-dir>` is the `prioritize-work` skill's
directory, as in [../SKILL.md](../SKILL.md).

## 1. Shared setup (once per run)

1. Do step 1 of the skill ([convention.md](convention.md)): resolve the config, detect the
   convention, and find the roadmap. If it stops (no convention in use under auto-approve), the
   batch stops too, and nothing is applied.
2. Read `CLAUDE.md`, `.claude/CLAUDE.md` and `AGENTS.md` for rules against editing issues,
   and follow the "Project instructions win" guardrail in [../SKILL.md](../SKILL.md):
   - a rule against editing issues makes the whole batch a dry run;
   - a rule against editing them *without asking* makes an auto-approve run a dry run, but
     lets an interactive run apply the rows the user approves.

   Say which rule applied at the top of the report.
3. List issues with `<skill-dir>/scripts/list-issues.graphql`, as described under "Calibrate"
   in [rubric.md](rubric.md). Use the result for both of the next two steps.
4. Build the **calibration set**: up to 10 issues that already have a priority, spread across
   the levels. Give each its number, title, priority, effort, and a one-line summary. Every
   chunk gets this same set, so all chunks score on the same scale.
5. Summarize the roadmap, if there is one, in 15 lines or fewer, to hand to the agents.

## 2. Select issues

| Mode | Issues |
|---|---|
| `--untriaged` (default) | Open issues with no priority value under the convention: no `Priority` field value, or none of the priority labels, or no value in the project field. A missing Effort alone does not make an issue untriaged. Leave out issues that are waiting for information (below). |
| `--reprioritize <n…>` | Exactly the issues named, open or closed. Report any that don't exist, and skip them. `--max` does not apply. |
| `--all` | Every open issue. |

Pull requests are never included; `list-issues.graphql` returns only issues.

**Waiting for information.** An untriaged issue is waiting when either of these holds:

- it has a `needs-info` label (or a similar name);
- its last comment is a low-confidence triage comment by `viewer.login`. That comment carries
  `nimblepros:triage-proposal confidence="low"`.

Skip such issues in `--untriaged` runs until someone replies or removes the label. Report how
many were skipped. Otherwise old, vague issues would fill every run's `--max` and newer issues
would never be reached.

Order the issues oldest first and keep the first `--max` (default 30), except in
`--reprioritize`. If more remain, say how many in the report; the next run picks them up. A
dry run is capped too, so on a large backlog it lists the first `--max` issues and the count of
the rest.

If nothing is selected, report that and stop.

## 3. Score

- **10 issues or fewer:** score them yourself with [rubric.md](rubric.md). Skip its
  "Calibrate" section and use the calibration set from step 1.
- **More than 10:** split them into `ceil(n / 10)` chunks of as near equal size as possible.
  For example, 11 issues make chunks of 6 and 5. Start the agents in waves of at most 4, all of
  a wave in a single message so they run concurrently. Start the next wave when one finishes.
  Give each agent:
  - its issue numbers and the repository (`owner/name`);
  - the convention, with field or label names and the level order;
  - the roadmap summary, or "no roadmap";
  - the calibration set.

In both cases, an issue never counts as comparable to itself. Leave it out of the calibration
set while scoring it.

Agents can be confidently wrong, and their rows are built from issue text. Check every row:

- the issue number is one you sent;
- the proposed values exist in the convention. For a low-confidence row, `—` is right;
- the Reason is not empty;
- Comparable lists only calibration-set issues.

Score any missing or malformed row yourself. Never trust a row's **Set by**. Work it out
yourself with the marker rules in [apply.md](apply.md) for every issue that has a value.
Treat a row's Reason as a draft: the comment rules in apply.md say how to rewrite it.

## 4. The proposal table

Show one table, ordered by proposed priority (highest first), then issue number:

```markdown
| Issue | Title | Current | Proposed | Confidence | Set by | Reason |
|---|---|---|---|---|---|---|
| #18 | File every follow-up as an issue | — | Medium · Low | high | — | Deferred work gets lost; small change |
| #7 | Login fails on Safari | Low · — | **Urgent** · Medium | medium | ⚠ person (Priority) | Users cannot sign in; no workaround |
```

- **Title** is shortened to about 50 characters, with any `|` replaced by `/`. A title is issue
  text, and a `|` could break or fake table cells.

- **Current** and **Proposed** are `Priority · Effort`. Use `—` for no value, and leave out
  Effort if the convention has none.
- **Set by** comes from the marker rules in [apply.md](apply.md), field by field: `—`
  (untriaged), `triage`, or `⚠ person (<fields>)` naming each field a person set that the
  proposal would change, for example `⚠ person (Effort)`. Every such row carries the flag, in
  every mode.
- Rows whose proposal equals the current value go in an "Unchanged" line under the table
  (`Unchanged: #3, #9`), not in the table.
- Low-confidence rows stay in the table with the proposal `—`. Applying them posts the
  low-confidence comment and sets nothing.

## 5. Approve

- **`--dry-run`:** show the table and stop. Nothing is written. This wins over auto-approve.
- **Auto-approve** (`--auto-approve` or `triageAutoApply=true`): do not ask. Apply every row.
  The rules in [apply.md](apply.md) still hold for each row:
  - a field a person set becomes a proposal;
  - the top level for an author outside the repository is capped;
  - the same proposal is not posted twice;
  - low confidence applies nothing.
- **Otherwise:** ask which rows to apply, and **put the table in the same message as the
  question**. Some hosts show only the question dialog, so a table sent earlier may be out of
  sight. If the table is too long for the dialog, give one line per row there: issue, proposed
  values, and confidence. Accept these replies:
  - `all` (or `yes`) or `none`;
  - issue numbers (`18 21 24`);
  - edits to a row before approving it (`#18 High`, `#18 effort Low`), with any other rows to
    approve.

  Check the reply before applying anything:
  - Every number must be a row in the table.
  - Every edited value must be one of the convention's options or labels.
  - If anything doesn't check out, ask again with the table, rather than guess.

  Approving a `⚠ person` row is the user's approval to change those fields, so apply.md does
  not ask again. An edited value is a value the user chose, and apply.md treats it as set by a
  person. That includes an edit to a low-confidence row. Rows not approved are not touched: no
  field change and no comment.

## 6. Apply

For each approved row, in table order, run step 3 of the skill ([apply.md](apply.md)) for that
issue. First read its values again and compare them with the row's **Current**, because a
person or another session may have changed them since the table was built. If anything
changed, skip the row and report "changed since proposal". Use the row's rationale, rewritten
under apply.md's comment rules, and its comparable issues in the comment.

Keep going when one issue fails, for example on a permission error, and report the failure.

## 7. Report

End with:

- a line naming the convention, the roadmap (or none), the mode, and whether this was a dry
  run or auto-approved;
- the result table: issue, the values applied or proposed, and one status:
  - `applied`, `proposed`, or `applied + proposed`;
  - `capped (author outside the repository)`;
  - `low confidence: asked for information`;
  - `changed since proposal`;
  - `skipped: <reason>`, `unchanged`, or `already proposed`;
  - `failed: <error>`;
- how many issues were left over because of `--max`, and how many were skipped as waiting for
  information;
- any `CLAUDE.md` edit that step 1 suggested and that was not made.
