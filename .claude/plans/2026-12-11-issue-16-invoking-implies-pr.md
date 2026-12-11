# Issue 16 — implement-feature: invoking the skill means a pull request is wanted

**GitHub Issue**: [#16](https://github.com/NimblePros/claude-plugins/issues/16)

## Overview

Some agent environments have a standing rule that a pull request may be created only when the user
explicitly asks for one. An agent that picked `implement-feature` itself can read step 6 as a workflow
default and stop before opening the PR (seen in Nimble-Tools/NimbleMetrics#705 → #721). The skill should
say that invoking it is the user's request for a PR, which satisfies such a rule, and give the user a way
to opt out.

## Assumptions

- "Invoking" covers the slash command `/workflow:implement`, the user naming the skill, and the agent
  choosing it for an "implement / fix / work on issue N" request: all are asks to take the issue to a PR.
- The opt-out applies only when the user says so in their own words (e.g. "don't open a PR", "just push
  the branch"). Then the agent stops after pushing and says so in the summary.
- Runs that legitimately end before step 6 (a triage-only question or a split proposal) are unchanged: the
  implication applies once the work is done.
- Version bump: workflow plugin 1.2.1 → 1.3.0 (a behaviour change to a skill), and `implement-feature`
  skill metadata 1.3 → 1.4.

## Phase 1: Skill text

- [x] `SKILL.md`: a "Pull request intent" section near the top, plus a guardrail line.
- [x] `references/pull-request.md`: repeat the rule at the top of "Pull request", with the opt-out.
- [x] `commands/implement.md`: note that running the command is the request for the PR.

## Phase 2: Docs and version

- [x] `docs/content/workflow/implement-feature.md`: mention it under step 6.
- [x] `plugins/workflow/.claude-plugin/plugin.json` → 1.3.0; `SKILL.md` metadata version → 1.4.

## Phase 3: Automated checks

This repo ships Markdown skills and manifests only, so there are no unit tests to add. The
automated coverage is the CI validators, which must pass:

- [x] `python scripts/validate_skills.py`
- [x] `dotnet run scripts/ValidateMarketplace.cs`
- [x] `claude plugin validate . --strict` and per plugin, if the CLI is available locally (otherwise CI).

## Phase 4: Independent review

- [ ] A separate agent with fresh context reviews the diff against the issue for correctness, missed
      requirements, consistency across files, and anything that could make an agent open a PR the user
      did not want (security), plus wording/readability.
- [ ] Address all significant findings, or record why not below.

## Phase 5: Verification

- [ ] Re-run the Phase 3 checks after the last change. (The default `verifyCommand` does not apply: the
      repo has no .NET solution.)

## Review notes

(filled in after Phase 4)
