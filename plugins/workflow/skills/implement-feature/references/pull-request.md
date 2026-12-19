# Step 6 — Open the pull request and summarize

## Pull request

Open the PR now, without asking for permission. Invoking this skill was the user's request
for it, and that satisfies a conditional rule that a pull request may be created only when the
user explicitly asks for one. It covers pushing the feature branch and opening this one PR; it is
not permission to merge, enable auto-merge, force-push, or push to the default or a protected
branch.

- If the user, at any point, or the project's instructions said not to open a PR or not to push,
  follow that: do only what is allowed, and say in the summary what was not done and why.
- If verification is not clean or significant review findings remain unresolved, open it as a
  draft (`gh pr create --draft`) and list what is failing in the PR body and in the summary.

Before opening the PR, make sure every follow-up has its issue (see "Follow-ups" in
[implement.md](implement.md)).

Push the branch and open a PR with `gh pr create`, targeting the default branch. The PR body
must include:

- A summary of all changes, organized by area if the change set is large.
- The test coverage added and the verification performed.
- `Fixes #NNN` (or `Closes #NNN`) for each issue the PR resolves, so merging closes them.
- `Relates to #NNN` for issues it touches but does not fully resolve. That includes the
  parent issue after a pivot to a sub-issue.
- A **Follow-ups** list with each follow-up issue by number (`#NNN: one-line summary`), or
  "None". A follow-up that couldn't be filed (see "When an issue can't be filed" in
  [implement.md](implement.md)) appears as `not filed: <reason>`.

Once the PR exists, update each follow-up issue filed in this run so its first line reads
`Follow-up from #NNN / PR #MMM` (`gh issue view <n> --json body`, then
`gh issue edit <n> --body-file -`). If no PR was opened, leave them as they are.

## Chat summary

End with a summary in chat covering:

- What the issue asked for and what was delivered.
- **Triage outcome**: whether you pivoted from a parent issue, and if so from which one
  and why.
- The plan file path, the branch name, and the PR URL (or, if the user asked for no PR, that
  none was opened).
- The test coverage added, and the verification results (build, tests, format).
- Review findings addressed and assumptions made.
- The follow-up issues filed, by number, or that there were none, plus anything listed as
  `not filed: <reason>`.
