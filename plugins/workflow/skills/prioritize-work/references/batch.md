# Batch triage — many issues at once

Use this procedure for more than one issue: every untriaged issue, a list to re-prioritize, or
every open issue. It runs the same three steps as a single issue. The shared work is done once,
and the scoring is split across `triage-agent` instances.

Here **you** means the command or skill running the batch. You do all the writing. The
`triage-agent` instances only read and score.

## 1. Shared setup (once per run)

1. Do step 1 of the skill ([convention.md](convention.md)): resolve the config, detect the
   convention, and find the roadmap. If it stops (no convention in use under auto-approve), the
   batch stops too, and nothing is applied.
2. Read `CLAUDE.md`, `.claude/CLAUDE.md` and `AGENTS.md` for rules against editing issues. If
   one forbids it, run the whole batch as a dry run, and say why at the top of the report.
3. List issues with `list-issues.graphql`, as described under "Calibrate" in
   [rubric.md](rubric.md). Use it for both of the next two steps.
4. Build the **calibration set**: up to 10 issues that already have a priority, spread across
   the levels. Give each its number, title, priority, effort, and a one-line summary. Every
   chunk gets this same set, so all chunks score on the same scale.
5. Summarize the roadmap, if there is one, in 15 lines or fewer, to hand to the agents.

## 2. Select issues

| Mode | Issues |
|---|---|
| `--untriaged` (default) | Open issues with no priority value under the convention: no `Priority` field value, or none of the priority labels, or no value in the project field. A missing Effort alone does not make an issue untriaged. |
| `--reprioritize <n…>` | Exactly the issues named, open or closed. Report any that don't exist, and skip them. |
| `--all` | Every open issue. |

Pull requests are never included; `list-issues.graphql` returns only issues.

Order the issues oldest first and keep the first `--max` (default 30). If more remain, say how
many in the report. The next run picks them up.

If nothing is selected, report that and stop.

## 3. Score

- **10 issues or fewer:** score them yourself with [rubric.md](rubric.md).
- **More than 10:** split them into chunks of about 10. Start one `triage-agent` per chunk,
  all in a single message so they run concurrently, at most 4 at a time. Give each agent:
  - its issue numbers and the repository (`owner/name`);
  - the convention, with field or label names and the level order;
  - the roadmap summary, or "no roadmap";
  - the calibration set.

Agents can be confidently wrong. Check every row: the issue number is one you sent, the
proposed values exist in the convention, and the reason is not empty. Score any missing or
malformed row yourself.

## 4. The proposal table

Show one table, ordered by proposed priority (highest first), then issue number:

```markdown
| Issue | Title | Current | Proposed | Confidence | Set by | Reason |
|---|---|---|---|---|---|---|
| #18 | File every follow-up as an issue | — | Medium · Low | high | — | Deferred work gets lost; small change |
| #7 | Login fails on Safari | Low · — | **Urgent** · Medium | medium | ⚠ person | Users cannot sign in; no workaround |
```

- **Current** and **Proposed** are `Priority · Effort`. Use `—` for no value, and leave out
  Effort if the convention has none.
- **Set by** comes from the marker rules in [apply.md](apply.md): `—` (untriaged), `triage`,
  or `⚠ person`. In `--reprioritize` and `--all` runs, every row where a person set the value
  and the proposal differs must carry `⚠ person`.
- Rows whose proposal equals the current value go in an "Unchanged" line under the table
  (`Unchanged: #3, #9`), not in the table.
- Low-confidence rows stay in the table with the proposal `—`. Applying them posts the
  low-confidence comment and sets nothing.

## 5. Approve

- **`--dry-run`:** show the table and stop. Nothing is written. This wins over auto-approve.
- **Auto-approve** (`--auto-approve` or `triageAutoApply=true`): do not ask. Apply every row.
  The rules in [apply.md](apply.md) still hold for each row: a row whose value a person set
  becomes a proposal comment, the same proposal is not posted twice, and low confidence
  applies nothing.
- **Otherwise:** ask which rows to apply, and **put the table in the same message as the
  question**. Some hosts show only the question dialog, so a table sent earlier may be out of
  sight. If the table is too long for the dialog, give one line per row there: issue, proposed
  values, and confidence. Accept these replies:
  - `all` (or `yes`) or `none`;
  - issue numbers (`18 21 24`);
  - edits to a row before approving it (`#18 High`, `#18 effort Low`), with any other rows to
    approve.

  Approving a `⚠ person` row is the user's approval to change that value. Rows not approved
  are not touched: no field change and no comment. If the reply is unclear, ask again rather
  than guess.

## 6. Apply

For each approved row, in table order, run step 3 of the skill ([apply.md](apply.md)) for that
issue. Classify its values again first, because a person may have changed them since the table
was built. If anything changed, skip the row and report "changed since proposal". Use the
row's rationale and comparable issues in the comment.

Keep going when one issue fails, for example on a permission error, and report the failure.

## 7. Report

End with:

- a line naming the convention, the roadmap (or none), the mode, and whether this was a dry
  run or auto-approved;
- the result table: issue, the values applied or proposed, and the status (`applied`,
  `proposed`, `skipped: <reason>`, `unchanged`, `already proposed`, `failed: <error>`);
- how many issues were left over because of `--max`;
- any `CLAUDE.md` edit that step 1 suggested and that was not made.
