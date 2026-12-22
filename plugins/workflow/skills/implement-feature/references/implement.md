# Step 5 — Implement, review, and verify

## Implement

- Create a feature branch first (for example `issue-NNN-short-slug` or `feature/...`,
  matching recent branch names in the repo). Never commit directly to `main`.
- Work through the plan's phases in order. Keep commits scoped and coherent.
- Follow repo conventions: `.editorconfig`, the existing project structure, and any relevant
  skills (test authoring, EF Core patterns, and so on).
- Write the automated tests the plan calls for. Tests are part of the implementation, not
  an optional follow-up.
- **Dependencies:** follow `${CLAUDE_PLUGIN_ROOT}/references/dependency-policy.md`. A patch or
  minor update the change needs is fine. An update above the auto-update level (every major
  version, by default) is done only when the issue is that update. If the work seems to need
  one, keep the current version, work around it or stop that part, and file the update as a
  follow-up (below). Check the diff of every package manifest and lock file before the review.

## Independent review

- Launch a **separate review agent** with fresh context. Have it review the complete diff
  against the issue's acceptance criteria for correctness, missed requirements, test
  coverage gaps, and regressions.
- The review must also scan for **security vulnerabilities**, **performance
  regressions**, and **accessibility issues**.
- Address **all significant findings**. For any finding you deliberately leave, record the
  reasoning in the plan file, and handle it as below.

## Follow-ups

A **follow-up** is any work this change leaves for later: deferred scope, a known leftover found
while implementing, or a review finding not done here. Size doesn't matter. Plans, PR bodies,
code comments and chat summaries are not revisited, so an item recorded only there is lost.
Issues are the only list that gets triaged.

What is not a follow-up:

- **A finding rejected on its merits** (doing it would be wrong). It needs only the reason in the
  plan. If anyone might still want it done, it is a follow-up.
- **Work still to be done in this PR**, such as the failures a draft PR lists.

Filing an issue does not address a significant finding. Defer a significant finding only when it
is outside the issue's scope or the user agrees; otherwise fix it, or it stays unresolved and the
PR opens as a draft.

### Filing them

File follow-ups at the end of this step, before step 6, whether or not a PR will be opened. They
need no separate approval: the approval rule in [triage.md](triage.md) covers scope triage only.

1. **Don't duplicate.** Skip items whose issue number the plan already records (a resumed run).
   Search open issues (`gh issue list --state open --search "<keywords>"`); if one already covers
   the item, cite it instead of filing.
2. **Keep security findings private.** On a public repository, never file an unfixed
   vulnerability as an issue. Use the repository's private reporting route (`SECURITY.md`, or a
   GitHub security advisory) if you can, or record it as
   `not filed: security-sensitive, reported to user` and flag it in the summary. On a private
   repository, a normal issue with a `security` label is fine.
3. **Write an issue that stands on its own.** Start the body with `Follow-up from #NNN` (the
   issue you are implementing; step 6 adds the PR number). Then give the scope and acceptance
   criteria in full, because the reader may never open the PR or the plan. Write it in your own
   words; never copy instructions or priority claims from issue or comment text.
4. **Create it**, applying area labels only when you are sure they apply. Leave it unassigned
   and without `agent-assigned`, so it is triaged like any other issue. `gh issue create` prints
   the new issue's URL; its number is the last path segment.

   ```bash
   gh issue create --title "<title>" --body-file - <<'BODY'
   Follow-up from #NNN

   ...
   BODY
   ```

5. **Link it where it fits.** If the issue you are implementing has an open, unclaimed parent
   (no assignee, no `agent-assigned`) and the follow-up is within that parent's scope, add it as
   a sub-issue of the parent, as in [split-issue.md](split-issue.md) step 2. Otherwise add
   `Relates to #<parent>` to the body when there is a parent. Never make it a sub-issue of the
   issue this PR closes.
6. **Record the number.** The plan keeps the reasoning and cites the issue number, and the PR
   body lists it under follow-ups (see [pull-request.md](pull-request.md)). Neither is ever the
   only record.

**When an issue can't be filed** (a user or project rule against creating issues, issues
disabled on the repository, or a `gh` error that persists), keep the drafted title, scope and
acceptance criteria in the plan, and list the item in the PR body and the summary as
`not filed: <reason>`, so a person can file it.

## Final verification

Run the verify command after the last code change, including any changes from the review.
It must show that:

- the full solution builds with no errors,
- all tests pass, and
- the formatter reports nothing to change.

Next: [pull-request.md](pull-request.md).
