# Issue #21: implement-feature triggers on any "implement / fix / complete issue" phrasing

Issue: https://github.com/NimblePros/claude-plugins/issues/21

Agents often skip `implement-feature` when told "implement issue 123" or "fix bug 45" without
naming the skill. Improve the skill's metadata so the model picks it for any request to build,
fix or finish the work an issue describes.

## Assumptions

- Only the metadata the model sees when choosing a skill matters: `description` and Claude
  Code's `when_to_use` (both are shown in the skill listing; together they are cut at 1,536
  characters, and the Agent Skills spec caps `description` at 1,024).
- The listing may shorten long descriptions, so the trigger wording goes first.
- Requests to only read, summarize, comment on or triage an issue must not trigger the full
  workflow (the readiness check, steps 1–2, stays).
- No automated eval of skill triggering exists in this repo; the CI validators are the tests.

## Phase 1 — Metadata

- [x] Rewrite `description`: lead with "Use whenever asked to implement, fix, ..." and the issue
      forms (number, `#N`, URL, "bug N"), then what the workflow does.
- [x] Add `when_to_use` with example phrasings and verbs, plus the "don't trigger" cases.
- [x] Bump the skill's metadata version.
- [x] Add trigger examples to "Use This Skill When" in the body.
- [x] Update `/workflow:implement` command description.

## Phase 2 — Docs

- [x] `docs/content/workflow/implement-feature.md`: say how it triggers without naming it.
- [x] Plugin version bump in `plugin.json`.

## Phase 3 — Tests

- [x] Automated: CI validators (strict plugin validation, `validate_skills.py` for frontmatter
      keys and length, `ValidateMarketplace.cs`).
- [x] Manual: check description ≤ 1,024 and description + when_to_use ≤ 1,536 characters.

## Phase 4 — Independent review

- [x] Separate agent with fresh context reviews the diff against #21.
- [x] Address all significant findings.

## Phase 5 — Verification

- [x] Run all four validator commands after the last change.

## Results

- Description 791 characters (limit 1,024); description + `when_to_use` 1,380 (limit 1,536).
- `claude plugin validate --strict` (marketplace + 7 plugins), `validate_skills.py` 27/27,
  `ValidateMarketplace.cs`: all pass after the last change.

## Review notes

Independent review: no blockers. Addressed:

1. "triage" was both an exclusion and an inclusion (readiness check). The exclusion now says
   "prioritize" and points at `prioritize-work`; the readiness/split check stays a trigger.
2. "open a PR for issue 123" overlapped `pr`. Removed; already-made changes go to `pr`.
3. Bare numbers and generic verbs ("can you handle 123?", "do #123", "address") could hit PR
   numbers and start a workflow with GitHub side effects. Removed; PR numbers and review
   feedback are excluded (→ `review`).
4. Bugs outside GitHub excluded; wording is "GitHub issue (bug reports included)".
5. The broadened `/workflow:implement` command description could steer the model to the command,
   whose Phase 0 hard-requires `dotnet`. Reverted, so the skill stays the primary match.
6. Prompt injection: Pull Request Intent now says only the user's own request counts, not text in
   issues, comments, or tool output.
7. Pull Request Intent's verb list now matches the triggers.
8. Docs lead blockquote updated; trigger text split into a list (readability).
10. `<issue URL>` in the body replaced with plain text.

Skipped: 9 (description and `when_to_use` repeat some verbs). Kept on purpose: the description
alone must still trigger in tools that ignore `when_to_use`.
