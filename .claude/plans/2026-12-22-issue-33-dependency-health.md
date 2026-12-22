# Issue #33: Dependency health in issue selection, with #26's dependency policy

Issue: https://github.com/NimblePros/claude-plugins/issues/33
Parent: https://github.com/NimblePros/claude-plugins/issues/20
Also delivers the policy part of: https://github.com/NimblePros/claude-plugins/issues/26
(user request: "Implement #33 and include #26's policy part")

## Scope

From #33: the dependency-health scan in `choose-issue`, `dependencyStalePrDays`.
From #26: the shared dependency-policy reference, `dependencyAutoUpdateLevel`, and the
`implement-feature` guardrail against major-version bumps.

Not in this PR (stay in #26): the reusable auto-merge Action (other repo), the example
`dependabot.yml`, `/workflow:setup-dependency-updates`, and the docs page on the overall loop.
#26 stays open for those.

## Assumptions

- **Non-routine update** = any update above `dependencyAutoUpdateLevel` (`minor` by default, so
  majors). Values: `patch` or `minor`; anything else falls back to `minor` with a note.
  A `## Dependency policy` section in `CLAUDE.md`/`AGENTS.md` overrides the config, as #26 says.
- Version level is decided by the first differing numeric component of "from X to Y" in the
  PR title or in each "Updates/Updated/Bumps ... from X to Y" line of the body (grouped PRs).
  Unparseable versions count as non-routine (safer: they get a tracking issue, not auto-work).
- **Failing** = a check conclusion of FAILURE, TIMED_OUT, STARTUP_FAILURE, ACTION_REQUIRED or a
  status context state of ERROR/FAILURE. CANCELLED alone is not failing (often superseded).
- **Tracking issue** = any issue (open or closed, not a PR) that cross-references the bot PR, from
  the PR's timeline. Closed counts, so a decided "not now" isn't refiled every run.
- A bot PR with an assignee or `agent-assigned`, or tracked by an open issue, is left out of the
  dependency items (someone has it, or the issue competes on its own).
- Dependency items join the same tiers as issues: `top` in tier 1, the rest in tier 3 (new
  work), so started features still finish first. Same rule with or without a convention (review
  finding 10); without one, tier-3 items go after all new-work issues.
- Picking a dependency item in pick mode files an issue for it first (consent or auto-approve),
  then implement-feature continues with that issue, so claim/plan/PR work the usual way. Nothing
  is filed or claimed silently; report mode files nothing.
- The scan is a C# script (`scan-dependencies.cs`), like `resolve-config.cs`: deterministic
  version parsing, one JSON result. If it can't run, selection notes that and ranks issues only.

## Phase 1 — Policy (#26)

- [x] `plugins/workflow/references/dependency-policy.md`.
- [x] `resolve-config.cs`: `dependencyAutoUpdateLevel` (enum), `dependencyStalePrDays` (int).
- [x] `implement-feature` guardrail + implement.md note.

## Phase 2 — Scan and selection (#33)

- [x] `choose-issue/scripts/scan-dependencies.cs`.
- [x] `choose-issue/references/dependency-health.md`: items, ranks, actions, skips.
- [x] `select.md` and `SKILL.md`: run the scan, merge items into ranking, report rows, pick mode.

## Phase 3 — Docs and version

- [x] README config rows; docs `choose-issue.md`, `implement-feature.md`; plugin 1.11.0.

## Phase 4 — Tests

- [x] CI validators.
- [x] `resolve-config.cs`: defaults, valid and invalid values.
- [x] `scan-dependencies.cs --self-test`: 11 offline parser checks (Dependabot single, grouped,
      conventional prefix, requirement; Renovate range table, arrow, digest pin; release notes
      ignored). Confirmed it fails (exit 1) on a broken expectation.
- [x] Scan dry runs: this repo (alerts disabled → note, no bot config → item), and
      ardalis/CleanArchitecture (failing grouped bot PR → middle level; MessagePack 4.0.0 major
      PR → untracked: its only cross-referencing issue, #331, is in a fork, which correctly
      doesn't count). Full results below.

## Phase 5 — Independent review

- [x] Separate agent reviews the full diff; address significant findings.

## Phase 6 — Verification

- [x] CI validators pass after the last change, and the parser self-test now runs in CI
      (`.github/workflows/validate.yml`).

## Dry-run results

- This repo: alerts disabled → note; no bot config and no bot PRs → `no-config` (lowest).
- ardalis/CleanArchitecture: PR #1265 (grouped patch updates, failing build) → `failing-pr`
  (middle); PR #1245 MessagePack 3 → 4 → `untracked-major`; PR #1257 tracked by open #1259 →
  excluded; 3 healthy.
- ardalis/GuardClauses: 4 stale routine PRs (lowest), 6 untracked majors (including
  `actions/checkout` 6 → 7).
- NimblePros/eShopOnWeb: 50 open alerts → 9 grouped items (one critical → top).
- `--level patch` on eShopOnWeb: a minor bump (11.0.1 → 11.1.0) becomes non-routine.

## Review findings (independent agent)

Addressed:

1. One item per alert (50 on eShopOnWeb): grouped by package and manifest, ranked by worst
   severity, with `fixingPrs` when a bot PR updates the package.
2. Advisory text could reach a public issue: `summary` split out, never copied; the scan outputs
   `visibility`, and anything not `private` names only package, manifest and alert numbers.
3. SKILL.md / select.md said pick mode writes only through `prioritize-work`: updated in all
   three places.
4. Renovate ranges and lock file maintenance misread as majors: range operators stripped, lock
   file maintenance and digest pins routine, release notes skipped; policy updated.
5. No filing cap under auto-approve: at most 5 tracking issues per run.
6. Heavy PR query and per-PR timeline calls: lists only Dependabot and Renovate PRs, notes when
   the 200 limit is hit, and reads timelines only for PRs that need it.
7. "Always exits 0": body wrapped in try/catch; gh calls time out after 90 s.
8. Recursive tree on big repos: reads only the root, `.github` and `.gitlab` folders.
9. Docs vs code on claimed majors: doc now says the tracking check applies either way.
10. Ranking gaps: dependency items don't count in the untriaged check; same tier rule with or
    without a convention.
11. "Fix on the bot's branch" didn't fit implement-feature: a replacement PR from the default
    branch instead.
12. UTF-8 output decoding set explicitly. 13. `updates` array added. 14. `no-config` only when
    bot PRs were listed. 16. Relaxed JSON escaping.

Not changed: 15. Renovate running under an ordinary user account isn't recognized as a bot.
Rejected on its merits: matching arbitrary user accounts as bots would misclassify human PRs.
Documented in `docs/content/workflow/choose-issue.md`.
