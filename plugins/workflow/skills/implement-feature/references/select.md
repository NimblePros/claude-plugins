# Step 0 — Choose the issue

Run this step only when no issue number or URL was given, for example "choose an issue and
implement it", `/workflow:implement` with no argument, or `/workflow:choose-issue --implement`.
With an issue given, skip to step 1.

Follow the `choose-issue` skill in **pick mode**. It lives in this plugin at
`skills/choose-issue/`; read its `SKILL.md`, then its `references/select.md`. Use their absolute
paths. It ranks Urgent work first, then features already started, then new work, and may triage
untriaged issues with the user's consent or auto-approve.

If no issue is eligible, stop and report its exclusions list.

Otherwise announce the pick in one line with its deciding reason, then continue at step 1
([context.md](context.md)) with that issue. Steps 1–6 are the same as for an issue the user
named.

**When the pick doesn't work out.** If a later step rules the issue out, come back here once and
take the next issue in the ranking you already have. If that one is ruled out too, stop and
report both. An issue is ruled out when:

- step 1 finds it closed, or assigned to someone else;
- step 2 finds no eligible sub-issue, or finds the parent ready to close;
- step 3 finds that someone else claimed it in the meantime (see [claim.md](claim.md)).

A split proposal from step 2 is not "ruled out": it ends the run, as it does for a named issue.
With auto-approve on, report the proposal and stop instead of asking.

Next: [context.md](context.md).
