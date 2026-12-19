# Step 1 — Detect the priority convention, and find the roadmap

## Resolve configuration

```bash
dotnet "${CLAUDE_PLUGIN_ROOT}/scripts/resolve-config.cs"
```

The resolver prints one `key=value` line per setting. Keys can be set in environment variables
(`NIMBLEPROS_*`), in `.tools/nimblepros/config.json`, or in the legacy `.claude/nimblepros.json`,
in that order of precedence. These keys matter here:

| Key | Meaning |
|---|---|
| `priorityConvention` | Declares the convention; skips detection. Same syntax as the `Convention:` line below. |
| `roadmapPath` | Path to the roadmap file, relative to the repository root. |
| `triageAutoApply` | `true` turns on auto-approve. |

If the resolver cannot run, treat every key as unset and carry on.

## Detect the convention

Check these in order and stop at the first that matches. Record which one matched; the result
line names it.

### 1. Declared by the project

Search `CLAUDE.md`, `AGENTS.md`, and `.claude/CLAUDE.md` at the repository root for a
`## Issue priority` section, then the `priorityConvention` config key. The section looks like
this:

```markdown
## Issue priority

Convention: issue-field `Priority` (Urgent > High > Medium > Low)
Effort: issue-field `Effort` (High > Medium > Low)
Roadmap: docs/roadmap.md
Untriaged = no Priority value. Severity labels (`severity:*`) set a minimum priority.
```

The `Convention:` line takes one of these forms:

- ``issue-field `<Field>` (<highest> > … > <lowest>)``
- ``labels `P0` > `P1` > `P2` > `P3` `` (any label names, highest first)
- ``project <number> field `<Field>` (<highest> > … > <lowest>)``

`Effort:` and `Roadmap:` are optional. A declaration wins over anything found below, even if
the declared field or labels are missing. In that case, stop and report the mismatch, because
the declaration is out of date.

### 2. Issue fields

```bash
gh api graphql -F owner='{owner}' -F repo='{repo}' -F query=@"<skill-dir>/scripts/repo-fields.graphql"
```

Look for a single-select field named `Priority`; the match ignores case. Its options rank by
`priority`, where `1` is the most important. A single-select field named `Effort` is the effort
convention; its option `1` is the most effort.

Issue fields are defined for the whole organization, so a repository has them even if it
never uses them. Use them as the convention only if some issue in the repository has a
`Priority` value. Check with `list-issues.graphql` (see [rubric.md](rubric.md)), first open
issues, then closed ones. If none has a value, note that the fields exist and go on to the next
check.

If `viewerCanSeeIssueFields` is false, or the field's `visibility` hides it from you, you can't
use issue fields. Fall through to the next check.

### 3. Labels

```bash
gh label list --limit 200 --json name,description
```

Priority labels match one of these patterns, ignoring case:

- `P0`–`P4`
- `priority:<x>`, `priority/<x>`, `priority-<x>`, `priority <x>`
- the bare names `urgent`, `high`, `medium`, `low`, `critical`

Rank them in this order:

- by number for `P0`–`P4`, where `P0` is highest;
- otherwise critical/urgent > high > medium/normal > low.

Use the label set as the convention only if some issue carries one of its labels. To check, run
`gh issue list --label "<name>" --state all --limit 1` for each label. Note a label set that is
defined but unused, and go on to the next check. Ignore `severity:*` labels here.

### 4. Projects v2

Use this only if the token has the `read:project` scope (`gh auth status` lists the scopes).
List the owner's projects and look for a single-select `Priority` field. Use it only if
items from this repository have a value in it:

```bash
gh project list --owner <owner> --format json
gh project field-list <number> --owner <owner> --format json
gh project item-list <number> --owner <owner> --limit 1000 --format json
```

If the scope is missing, say that this check was skipped and why. Never ask the user to change
the token's scopes as part of a triage run.

### 5. Nothing in use

No declaration, and no convention that any issue uses yet.

- **Interactive:** ask the user which convention to use. Offer the ones that exist but are
  unused: issue fields, a defined label set, or a Projects field. If the repository belongs to
  an organization, recommend issue fields; the defaults are `Priority`
  (Urgent/High/Medium/Low) and `Effort` (High/Medium/Low). Otherwise recommend `P0`–`P3`
  labels. Create nothing until the user picks one, and nothing at all in a dry run.
- **Auto-approve:** stop. Report that no convention is in use, list the candidates, and
  suggest declaring one in `CLAUDE.md` or in the `priorityConvention` setting. Apply nothing.

### Record what you detected

If the convention came from checks 2–5, propose adding the `## Issue priority` section to
`CLAUDE.md` (or to `AGENTS.md`, if the repository uses that and not `CLAUDE.md`), so later runs
skip detection. Ask before editing the file. With auto-approve on, or in a dry run, put the
proposed section in the result instead of editing.

## Find the roadmap

The roadmap feeds the "roadmap fit" factor. Look in this order:

1. A `Roadmap:` line in the `## Issue priority` section, or any other roadmap path named in
   `CLAUDE.md` or `AGENTS.md`.
2. The `roadmapPath` config key.
3. `ROADMAP.md` at the repository root, then `docs/ROADMAP.md` (match these names ignoring case).
4. **Interactive:** ask the user whether a roadmap lives somewhere else. It might be a file, a
   pinned issue, or a URL the agent can read. If they name one, offer to add a `Roadmap:` line to
   `CLAUDE.md` so the question isn't asked again. **Auto-approve:** skip this question.
5. If there is still no roadmap, score without roadmap fit and say so: "no roadmap; roadmap fit
   not scored".

Read the roadmap once per run, and share it across every issue in a batch.

Next: [rubric.md](rubric.md).
