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

- [x] `git mv` select.md and select-candidates.graphql into `skills/choose-issue/`.
- [x] `choose-issue/SKILL.md` (report mode and pick mode, guardrails).
- [x] `implement-feature/references/select.md` becomes a short step 0 stub that follows
      `choose-issue` in pick mode; fix `claim.md`, `SKILL.md` links and guardrail text.

## Phase 2 — Ranking

- [x] Query: `blocking` (open issues it blocks), parent `subIssuesSummary` with
      `percentCompleted`.
- [x] Effective priority (own, parent, blocking chain), WIP tier, unblocks count; reasons in the
      announcement and the report table.

## Phase 3 — Command and docs

- [x] `commands/choose-issue.md` (`[--implement]`).
- [x] `commands/implement.md` mention.
- [x] Docs page `docs/content/workflow/choose-issue.md`, `_index.md`, `implement-feature.md`
      step 0 summary, plugin README, version bump.

## Phase 4 — Tests

- [x] Automated: CI validators (strict plugin validation, `validate_skills.py`,
      `ValidateMarketplace.cs`).
- [x] Query runs live against this repo.
- [x] Live dry run of `/workflow:choose-issue` on this repo (scored by following the skill),
      recorded in the PR.

## Phase 5 — Independent review

- [x] Separate agent reviews the full diff against #31; address significant findings.

## Phase 6 — Verification

- [x] All validators pass after the last change.

## Results

- `select-candidates.graphql` runs live (7 open issues, one page, 4 points).
- Live report-mode dry run, by a fresh agent following only the command and skill files:
  pick #26 (only eligible issue, Medium, new work); #19/#20 out (open sub-issues), #23 and #31
  assigned/claimed (#23 also has PR #29), #32/#33 blocked by #31. Nothing written. Recorded in
  the docs page as the example.
- Validators: strict plugin validation (marketplace + 7 plugins), `validate_skills.py` 28/28,
  `ValidateMarketplace.cs`: all pass after the last change.

## Dry-run findings addressed

- Defined the deciding reason for a single eligible issue ("only eligible issue").
- Query returns the linked PR numbers (the report names them) and the parent's label
  `totalCount` (overflow → ineligible, like the other capped connections).
- Severity floors (`severity:critical`/`high`) applied to base priority, matching the rubric and
  this repo's CLAUDE.md.
- Report table: "or all of them, if fewer".
- Command notes that `Write`/`Edit` are only for `--implement`.

## Review findings addressed

1. Deciding reason now always leads with the tier reason (Urgent, blocks Urgent, finishes #N),
   then the tiebreaker.
2. Documented the one case where report and pick mode differ: pick mode may triage first.
3. `--implement`: `gh auth` check runs first and Phase 0 of `implement.md` runs before the
   handoff; Pull Request Intent in `implement-feature` lists `/workflow:choose-issue --implement`.
4. Unblocks count limited to this repository.
5. "highest-priority" wording replaced everywhere step 0 is described; full key list in the
   guardrail.
6. The self-promotion rule covers parent inheritance too.
7. "Started" counting not-planned/duplicate closures: documented as a known, accepted limitation
   (telling them apart needs a query per parent).
8. Restored "pick mode under auto-approve asks the user nothing".
9. Examples use hypothetical numbers in the skill and the real dry run in the docs; no logins.
10. Docs mention severity floors and started-first inside the Urgent tier.
14. Milestone column left out when no listed issue has one.

Not changed: 12 (smaller `labels` page size) — the query costs 4 points a page; shrinking it
would make the overflow-means-ineligible rule fire on repos with many labels. 11 and 13 were
already covered by the dry-run fixes.
