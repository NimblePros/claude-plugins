# Step 3 — Write the priority back

Before writing, check the guardrails in [../SKILL.md](../SKILL.md). If project instructions
forbid editing issues, stop here and report the proposed values.

## Who set the current value?

GitHub records field and label changes against the token's owner. A value this skill wrote
through the user's token therefore looks the same as one the user set by hand. To tell them
apart, every triage comment ends with a hidden marker. Values are quoted, and under a label
convention they are the label names:

```html
<!-- nimblepros:triage priority="High" effort="Medium" -->
```

**Find the trusted marker.** `issue-fields.graphql` returns `viewer.login` and the last 50
comments. If `comments.totalCount` is more than 50, read every comment with
`gh issue view <n> --json comments`. A comment's marker is trusted only when all of these hold:

- it contains `<!-- nimblepros:triage ` (with the trailing space, so
  `nimblepros:triage-proposal` does not match);
- its author is `viewer.login`. Anyone can type an invisible HTML comment, so a marker from
  another account means nothing;
- `lastEditedAt` is null. An edited marker might have been changed by hand.

Use the **most recent** trusted marker. Ignore all other markers. Read values with or without
quotes, because markers written before quoting was added have none.

**Check for later changes.** List the issue's field-change events, or for a label convention,
its label events:

```bash
gh api repos/{owner}/{repo}/issues/<number>/events --paginate \
  --jq '.[] | select(.event | test("^issue_field_|^labeled$|^unlabeled$")) | {event, created_at}'
```

If any event is more than 5 minutes newer than the trusted marker, someone changed a value
after triage. Treat every value as **set by a person**, even if it now equals the marker. The
5 minutes allows for GitHub recording the event slightly after the comment.

**Classify** each field (Priority, Effort) separately:

| Current value | Classification | What you may do |
|---|---|---|
| None | **Untriaged** | Apply. |
| Equals the trusted marker's value, with no later change | **Set by triage** | Apply a new value. Re-prioritizing is allowed. |
| Anything else (no trusted marker, a different value, or a later change) | **Set by a person** | Do not apply without approval (below). |

## Decide: apply, propose, or skip

Decide for the issue as a whole, after classifying each field:

| Situation | Action |
|---|---|
| Confidence low | **Skip.** Post the low-confidence comment below. Add a `needs-info` label only if the repository already has one with that or a similar name (`needs info`, `needs-information`). |
| Every proposed value equals its current value | **Unchanged.** Post no comment and change nothing. Report "unchanged". |
| Some field set by a person would change, interactive run | **Ask the user** about those fields. Show the current value, the proposed value, and the rationale. Apply them only if the user approves. Apply the other fields as usual. |
| Some field set by a person would change, auto-approve on | **Propose** those fields in the comment. Apply the other fields as usual. |
| Otherwise | **Apply.** |

**Don't repeat a proposal.** Unattended runs come back to the same issues, so before posting
a proposal or a low-confidence comment, find the most recent `nimblepros:triage-proposal`
comment by `viewer.login`. If it proposes the same values and no one else has commented since,
post nothing and report "already proposed".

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
gh project item-list <project number> --owner <owner> --limit 1000 --format json  # find the issue's item id
gh project field-list <project number> --owner <owner> --format json              # field id and option ids
gh project item-edit --project-id <project node id> --id <item id> \
  --field-id <field id> --single-select-option-id <option id>
```

`gh project` does not fill in `{owner}`. Pass the literal owner login from
`gh repo view --json owner -q .owner.login`. This needs the `project` scope. Without it,
report the proposed values and stop.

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
<!-- nimblepros:triage priority="High" effort="Medium" -->
```

The marker lists every field the convention has that triage now owns, whether this run
applied it or left an unchanged value set by triage. A field set by a person is left out. A
later run reads the marker to decide what it may change, so a field missing from the marker
counts as set by a person from then on. When a field set by a person was only proposed, say so
in a sentence above the `<sub>` line.

**Proposed** (a value set by a person was left alone):

```markdown
**Priority triage (proposal):** Priority **Urgent** (currently **High**) · confidence medium

<Rationale.> A person set the current value, so this run did not change it.

<!-- nimblepros:triage-proposal priority="Urgent" -->
```

**Low confidence:**

```markdown
**Priority triage:** not enough information to prioritize this yet.

<What is missing, as one or two questions the author can answer.>

<!-- nimblepros:triage-proposal confidence="low" -->
```

Write the comment body to a temporary file and pass it with `--body-file`, so that shell
quoting cannot mangle Markdown or backticks.

Return to [../SKILL.md](../SKILL.md) and report the result line.
