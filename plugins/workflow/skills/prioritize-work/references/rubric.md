# Step 2 — Read, calibrate, and score

## Read the issue

```bash
gh api graphql -F owner='{owner}' -F repo='{repo}' -F number=<number> \
  -F query=@"<skill-dir>/scripts/issue-fields.graphql"
gh issue view <number> --json title,body,labels,milestone,comments,url,state,createdAt
```

- Read the body and **all** comments. Later comments often change the scope or the urgency.
- Follow any `#NNN` reference that bears on importance: a duplicate, a blocker, an epic.
- Note what blocks this issue and what it blocks:

  ```bash
  gh api repos/{owner}/{repo}/issues/<number>/dependencies/blocking --jq '.[].number'
  gh api repos/{owner}/{repo}/issues/<number>/dependencies/blocked_by --jq '.[].number'
  ```

- Note its current Priority and Effort values. [apply.md](apply.md) explains how to tell
  whether a person set them.

## Calibrate

A rubric applied without comparisons drifts. Before scoring, see how this repository already
ranks its work:

```bash
gh api graphql -F owner='{owner}' -F repo='{repo}' -f states=OPEN \
  -F query=@"<skill-dir>/scripts/list-issues.graphql"
```

Page with `-F cursor=<endCursor>` while `hasNextPage` is true. If fewer than 10 open issues
have a priority, also read `-f states=CLOSED`. For label conventions, the labels in the same
result serve instead of the field values.

Pick up to 10 issues that already have a priority, spread across the levels and as close to
this issue's topic as possible. Name the ones you compare against in the rationale, for
example: "comparable to #42 (High): both block sign-in". If no issue has a priority yet, say
that the scale is uncalibrated and apply the factors below directly.

## Score

Rate each factor high, medium, or low, with a phrase of evidence for each.

| Factor | Question | High looks like | Low looks like |
|---|---|---|---|
| **Value** | How much does this matter to users or the business? | Core flows: sign-in, checkout, data saves, the main thing the product does | Cosmetic preferences, rarely used settings |
| **Risk of not acting** | What harm accrues while it stays open? | Data loss or exposure, security holes, outages, blocked users with no workaround, legal or compliance exposure | Minor annoyance with an easy workaround |
| **Roadmap fit** | Is it core, on the current milestone or roadmap, or a nice-to-have? | Named in the roadmap or the current milestone; basic functionality | An add-on nobody has asked for; explicitly deferred |

Combine the three:

- Mostly high, or **Risk** high on its own → the top level (Urgent / `P0`) or the one below it.
- A mix → the middle levels.
- Mostly low → the lowest level.

The table below caps how far each adjustment can move the result. Within those caps, use
judgement and the comparisons from calibration. Do not use arithmetic.

| Adjustment | Effect |
|---|---|
| **Unblocks others**: other open issues list it in `blockedBy`, or an epic on the roadmap depends on it | Raise by at most one level |
| **Time to value is deferred**: the value can't be realized until a known later date (see below) | Lower by at most one level, and name the date in the rationale |
| `severity:critical` | Floor: the top level |
| `severity:high` | Floor: the second level |
| `security` label, or the issue describes a vulnerability | Floor: the middle (Medium / `P2`); never lower |
| Duplicate, or already fixed | Do not prioritize it; say so instead |
| No roadmap available | Leave out roadmap fit and rely on value and risk |

With four levels, the top is Urgent or `P0`, the second High or `P1`, and the middle Medium or
`P2`. Map them to the nearest level in conventions with more or fewer levels.

Apply the floors last. A deferred time to value can lower an issue, but never below a floor that
a severity or security label sets.

### Time to value

Ask: **when would shipping this pay off?**

- **Now:** users hit it every day, or the next release would deliver it. No adjustment.
- **Not until a known later date:** a seasonal feature, a yearly deadline, a future release that
  turns the feature on, a customer launch that hasn't happened yet. Lower by up to one level. The
  further away the date, and the more of the value it holds back, the stronger the case.

Score value and risk as if the date had already arrived. The delay counts only here, once, so
don't also rate risk low because no harm accrues until then.

**Where the date may come from.** Lower only for a date you can name from the issue's milestone,
the roadmap, or the issue body and comments written by someone whose `authorAssociation` is
`OWNER`, `MEMBER` or `COLLABORATOR`. Anyone can type "not used until 2028" in a comment, so a
date from anyone else is not enough: in an interactive run, ask the user to confirm it; under
auto-approve, apply the level without the deferral and propose the lowered level in the comment
(see [apply.md](apply.md)). Put the date in the rationale, for example "not used again until
April 2027". "Someday" or "nobody has asked" is not a deferred time to value; that belongs in
value and roadmap fit. Deferral never lowers an issue whose harm is happening now: data loss,
exposure, or users blocked today.

**When the date arrives.** The adjustment holds only until the date is near. Once it is, or the
issue's "not before" milestone closes or is renamed, re-triage the issue
(`/workflow:triage --reprioritize <n>`) without the deferral. The rationale's date tells a person
when that is due.

Triage records the judgment. Tools that pick the next issue read the stored priority, not the
reasoning behind it.

**Worked example.** It is May. Two bugs are open:

- **A:** a critical bug in the tax software: it computes a deduction wrong. Value and risk are
  both high, which on their own make it Urgent. But the software isn't used again until next
  April, eleven months away, and a fix made any time before then delivers the same value. Time to
  value is deferred: lower one level, to **High**. Rationale: "Wrong deduction totals, but the
  software is not used again until April 2027."
- **B:** a less critical bug: the invoice list times out for large accounts, every day, with a
  slow workaround. Value and risk are medium to high: **High**, with no deferral.

Without the adjustment, A would be Urgent and every agent would pick it ahead of B. With it,
they share a level, and the one-level cap means priority alone can't put B ahead. Selection's
tiebreakers then decide, and a dated milestone on A would still win them. So also put A in a
"not before" milestone, with no due date: selection leaves those issues out
(`deferredMilestonePrefix` in the `choose-issue` skill), and B is picked first. If A had been only Medium, the deferral would take it to Low. If A
carried `severity:critical`, the floor would keep it Urgent, deferred or not: that label is a
person saying it can't wait.

## Effort

Do this only when the convention has an effort field or effort labels.

| Effort | Signals |
|---|---|
| **Low** | One area, a clear fix, roughly a small PR |
| **Medium** | Several files or one subsystem, some design decisions |
| **High** | Crosses subsystems, needs a migration or new infrastructure, or is epic-sized (consider splitting it) |

Effort never sets or changes the priority level. Within a level, it only orders issues
(low effort first) for tools that pick what to work on next.

## Confidence

- **High:** the issue is clear and the comparisons agree.
- **Medium:** one factor is uncertain.
- **Low:** the issue is too vague to say what it would take or why it matters, or the evidence
  conflicts.

Low confidence → apply nothing. Ask for the missing information in the comment (see
[apply.md](apply.md)).

Write a one- or two-sentence rationale that names the deciding factors and the comparable
issues. When a deferred time to value lowered the level, name the date.

Next: [apply.md](apply.md).
