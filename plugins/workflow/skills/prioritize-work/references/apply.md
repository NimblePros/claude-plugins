# Step 3 — Write the priority back

Before writing, check the guardrails in [../SKILL.md](../SKILL.md). If project instructions
forbid editing issues, stop here and report the proposed values.

## Who set the current value?

GitHub records field and label changes against the token's owner. A value this skill wrote
through the user's token therefore looks the same as one the user set by hand. To tell them
apart, every triage comment ends with a hidden marker:

```html
<!-- nimblepros:triage priority=High effort=Medium -->
```

Use only the issue's **most recent** comment that contains `<!-- nimblepros:triage ` (with
the trailing space, so `nimblepros:triage-proposal` does not match). The comments come from
`issue-fields.graphql`; if the issue has more than 50 comments, use `gh issue view <n>
--comments` to read the rest. Classify each value, Priority and Effort separately:

| Current value | Classification | What you may do |
|---|---|---|
| None | **Untriaged** | Apply. |
| Equals the value in the latest marker | **Set by triage** | Apply a new value. Re-prioritizing is allowed. |
| Anything else (no marker, or the value differs from the marker) | **Set by a person** | Do not apply. Propose it (below). |

Proposal comments carry `nimblepros:triage-proposal`. They never count as a marker.

## Decide: apply, propose, or skip

| Situation | Action |
|---|---|
| Confidence low | **Skip.** Post the low-confidence comment below. Add a `needs-info` label only if the repository already has one with that or a similar name (`needs info`, `needs-information`). |
| Proposed value equals the current value | **Unchanged.** Post no comment and change nothing. Report "unchanged". |
| Value set by a person, interactive run | **Ask the user.** Show the current value, the proposed value, and the rationale. Apply only if they approve. |
| Value set by a person, auto-approve on | **Propose.** Post the proposal comment. Change nothing. |
| Otherwise | **Apply.** |

## Apply: issue fields

Get the field ids and option ids from `repo-fields.graphql` (step 1) and the issue's node id
from `issue-fields.graphql` (step 2). Then set Priority and Effort in one call. Repeating
`fields[][fieldId]` starts the next field:

```bash
gh api graphql -F query=@"<skill-dir>/scripts/set-fields.graphql" \
  -f issueId=<issue node id> \
  -f 'fields[][fieldId]=<Priority field id>' -f 'fields[][singleSelectOptionId]=<option id>' \
  -f 'fields[][fieldId]=<Effort field id>'   -f 'fields[][singleSelectOptionId]=<option id>'
```

Leave out any field you are not changing. The response lists the issue's values after the
change; check that they match what you meant to set. The `suggest`, `rationale`, and
`confidence` inputs of the mutation do not store anything you can read back. Do not use them;
the comment carries the rationale.

If `viewerCanSetFields` is false, the token cannot write the fields. Report the proposed values
and stop.

## Apply: labels

Add the new label and remove every other label from the same priority set in one call, so the
issue never has two priorities:

```bash
gh issue edit <number> --add-label <new> --remove-label <old>
```

Do the same for effort labels if the convention has them. Never create priority labels during
a triage run unless the user chose that convention in step 1.

## Apply: Projects v2

```bash
gh project item-list <project number> --owner '{owner}' --format json   # find the item id for the issue
gh project field-list <project number> --owner '{owner}' --format json  # field id and option ids
gh project item-edit --project-id <project node id> --id <item id> \
  --field-id <field id> --single-select-option-id <option id>
```

This needs the `project` scope. Without it, report the proposed values and stop.

## Comment

Post one comment per issue on which you applied or proposed something:

```bash
gh issue comment <number> --body-file <file>
```

**Applied:**

```markdown
**Priority triage:** Priority **High** · Effort **Medium** · confidence high

<One or two sentences: the deciding factors.> Comparable: #12 (High), #31 (Medium).
Roadmap: <path, or "none, so roadmap fit was not scored">.

<sub>Set by an agent. If you change these values, later triage runs will leave your choice alone.</sub>
<!-- nimblepros:triage priority=High effort=Medium -->
```

The marker lists only fields the convention has. If you applied a field you were allowed to
change and proposed one you were not, the marker carries only the applied field. The proposed
field goes in a sentence above the `<sub>` line.

**Proposed** (a value set by a person was left alone):

```markdown
**Priority triage (proposal):** Priority **Urgent** (currently **High**) · confidence medium

<Rationale.> A person set the current value, so this run did not change it.

<!-- nimblepros:triage-proposal priority=Urgent -->
```

**Low confidence:**

```markdown
**Priority triage:** not enough information to prioritize this yet.

<What is missing, as one or two questions the author can answer.>

<!-- nimblepros:triage-proposal confidence=low -->
```

Write the comment body to a temporary file and pass it with `--body-file`, so that shell
quoting cannot mangle Markdown or backticks.

Return to [../SKILL.md](../SKILL.md) and report the result line.
