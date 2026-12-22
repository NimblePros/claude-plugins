# Issue #31: choose-issue skill and /workflow:choose-issue, with WIP-aware ranking

Issue: https://github.com/NimblePros/claude-plugins/issues/31
Parent: https://github.com/NimblePros/claude-plugins/issues/20 (plan and decisions in its comments)

## Decisions (from the maintainer, on #20)

- Command name `/workflow:choose-issue`.
- An issue that blocks Urgent work is Urgent (blocking inheritance).
- Minimize WIP: finish what's started before starting new non-urgent work.

## Assumptions

- "Started feature" = an open parent with at least one closed sub-issue. One level only.
- Blocking inheritance follows `blocking` up to 3 hops within this repo's open issues; issues in
  other repos and cycles are ignored. The blocked issue contributes its own or parent-inherited
  priority.
- Ranking tiers: (1) effective top level, WIP first inside it; (2) WIP; (3) the rest. Inside
  each tier: effective priority → (tier 2: parent % done) → milestone → unblocks count → effort →
  age.
- With no convention there is no tier 1; WIP still applies.
- The report mode never triages or writes; it only says that untriaged issues could outrank.
- `--implement` means: run `implement-feature` with no issue named, whose step 0 is this same
  selection, so both entry points pick the same issue.

## Phase 1 — Move selection into a skill

- [ ] `git mv` select.md and select-candidates.graphql into `skills/choose-issue/`.
- [ ] `choose-issue/SKILL.md` (report mode and pick mode, guardrails).
- [ ] `implement-feature/references/select.md` becomes a short step 0 stub that follows
      `choose-issue` in pick mode; fix `claim.md`, `SKILL.md` links and guardrail text.

## Phase 2 — Ranking

- [ ] Query: `blocking` (open issues it blocks), parent `subIssuesSummary` with
      `percentCompleted`.
- [ ] Effective priority (own, parent, blocking chain), WIP tier, unblocks count; reasons in the
      announcement and the report table.

## Phase 3 — Command and docs

- [ ] `commands/choose-issue.md` (`[--implement]`).
- [ ] `commands/implement.md` mention.
- [ ] Docs page `docs/content/workflow/choose-issue.md`, `_index.md`, `implement-feature.md`
      step 0 summary, plugin README, version bump.

## Phase 4 — Tests

- [ ] Automated: CI validators (strict plugin validation, `validate_skills.py`,
      `ValidateMarketplace.cs`).
- [ ] Query runs live against this repo.
- [ ] Live dry run of `/workflow:choose-issue` on this repo (scored by following the skill),
      recorded in the PR.

## Phase 5 — Independent review

- [ ] Separate agent reviews the full diff against #31; address significant findings.

## Phase 6 — Verification

- [ ] All validators pass after the last change.
