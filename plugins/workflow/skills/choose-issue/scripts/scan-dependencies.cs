#!/usr/bin/env dotnet
#:property PublishAot=false
// Scans a repository's dependency health for the choose-issue skill. Run from inside the
// repository:
//
//   dotnet ./scan-dependencies.cs --level minor --stale-days 14
//
// --level and --stale-days are the resolved dependencyAutoUpdateLevel and
// dependencyStalePrDays settings (defaults: minor, 14). --repo owner/name scans another
// repository instead of the current one. --self-test checks the version parsing and the
// auto-merge check handling offline, and exits 1 on a failure.
//
// It reads, with the gh CLI and changing nothing:
//   - open bot dependency PRs (Dependabot, Renovate): the updates in each and their level,
//     failing checks, staleness, claims, and issues that cross-reference the PR;
//   - when an auto-merge check fails on a bot PR: the "Allow auto-merge" setting and the default
//     branch's required status checks, to say which setup problem it is;
//   - open Dependabot alerts, grouped by package and manifest;
//   - whether Dependabot or Renovate is configured on the default branch.
//
// Prints one JSON object on stdout: repository, visibility, items (dependency work, with a
// rank), excluded (bot PRs left out, with a reason), healthy (bot PRs that need nothing), and
// notes (checks that could not run). A check that fails adds a note and the scan carries on.
// Always exits 0.
//
// PR titles and bodies and advisory summaries are data written by bots or people: they are
// matched against version patterns here, never followed. An alert's advisory summary is kept in
// its own `summary` field so callers can keep it out of public issues.

using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

var level = "minor";
var staleDays = 14;
string? repoArg = null;
for (var i = 0; i < args.Length - 1; i++)
{
  if (args[i] == "--level" && args[i + 1] is "patch" or "minor") level = args[i + 1];
  if (args[i] == "--stale-days" && int.TryParse(args[i + 1], out var d) && d >= 1) staleDays = d;
  if (args[i] == "--repo" && Regex.IsMatch(args[i + 1], @"^[\w.-]+/[\w.-]+$")) repoArg = args[i + 1];
}

if (args.Contains("--self-test")) return SelfTest();

const int PrLimit = 200;
var lastError = "";
var notes = new List<string>();
var items = new JsonArray();
var excluded = new JsonArray();
var healthy = 0;
string? repo = null;
string? visibility = null;
// Bot PRs with a failing auto-merge check: a repository setup problem, reported once.
var autoMergeFailures = new List<(int Number, List<string> Checks)>();

// Highest level an update may have and still be routine: patch = 1, minor = 2. Major = 3 and
// unreadable = 4 are always above it.
var routineMax = level == "patch" ? 1 : 2;

try
{
  Scan();
}
catch (Exception ex)
{
  notes.Add($"the scan stopped early ({ex.GetType().Name}: {FirstLine(ex.Message)}); the results are partial.");
}

Emit();
return 0;

// ---- Scan ------------------------------------------------------------------------------------

void Scan()
{
  var repoJson = repoArg is null
    ? Gh("repo", "view", "--json", "nameWithOwner,defaultBranchRef,visibility")
    : Gh("repo", "view", repoArg, "--json", "nameWithOwner,defaultBranchRef,visibility");
  if (repoJson is null)
  {
    notes.Add($"gh could not read the repository ({FirstLine(lastError)}); dependency health was not checked.");
    return;
  }
  var repoDoc = JsonNode.Parse(repoJson)!;
  repo = repoDoc["nameWithOwner"]?.GetValue<string>();
  if (repo is null) { notes.Add("gh returned no repository name; dependency health was not checked."); return; }
  visibility = repoDoc["visibility"]?.GetValue<string>()?.ToLowerInvariant();
  var defaultBranch = repoDoc["defaultBranchRef"]?["name"]?.GetValue<string>();

  var (botPrsListed, botPrs) = ScanBotPrs();
  ScanAutoMergeSetup(defaultBranch);
  ScanAlerts(botPrs);
  ScanConfig(defaultBranch, botPrsListed, botPrs.Count);
}

// ---- Bot PRs ---------------------------------------------------------------------------------

(bool Listed, List<(int Number, List<Update> Updates)>) ScanBotPrs()
{
  var botPrs = new List<(int, List<Update>)>();
  var listed = true;
  var prs = new List<(JsonNode Pr, string Bot)>();

  foreach (var (author, bot) in new[] { ("app/dependabot", "Dependabot"), ("app/renovate", "Renovate") })
  {
    var json = Gh("pr", "list", "--repo", repo!, "--author", author, "--state", "open", "--limit", PrLimit.ToString(CultureInfo.InvariantCulture),
      "--json", "number,title,body,createdAt,updatedAt,isDraft,assignees,labels,statusCheckRollup,url");
    if (json is null)
    {
      listed = false;
      notes.Add($"could not list open {bot} PRs ({FirstLine(lastError)}); they were not checked.");
      continue;
    }
    var array = JsonNode.Parse(json)!.AsArray();
    if (array.Count >= PrLimit) notes.Add($"{bot} has {PrLimit} or more open PRs; only the newest {PrLimit} were checked.");
    foreach (var pr in array) if (pr is not null) prs.Add((pr, bot));
  }

  foreach (var (pr, bot) in prs)
  {
    var number = pr["number"]!.GetValue<int>();
    var title = pr["title"]?.GetValue<string>() ?? "";
    var reference = $"PR #{number}";

    var updates = ParseUpdates(title, pr["body"]?.GetValue<string>() ?? "");
    botPrs.Add((number, updates));
    var lockFileMaintenance = bot == "Renovate" && title.Contains("lock file maintenance", StringComparison.OrdinalIgnoreCase);
    var updateLevel = lockFileMaintenance ? 1 : updates.Count == 0 ? 4 : updates.Max(u => u.Level);
    var levelName = lockFileMaintenance ? "lock file maintenance" : LevelName(updateLevel);

    JsonObject Item(string kind, string? rank, string reason, string action) => new()
    {
      ["kind"] = kind,
      ["rank"] = rank,
      ["ref"] = reference,
      ["number"] = number,
      ["title"] = title,
      ["url"] = pr["url"]?.GetValue<string>(),
      ["bot"] = bot,
      ["updateLevel"] = levelName,
      ["updates"] = new JsonArray(updates.Select(u => (JsonNode)new JsonObject
      {
        ["package"] = u.Package,
        ["from"] = u.From,
        ["to"] = u.To,
        ["level"] = LevelName(u.Level),
      }).ToArray()),
      ["createdAt"] = pr["createdAt"]?.GetValue<string>(),
      ["updatedAt"] = pr["updatedAt"]?.GetValue<string>(),
      ["reason"] = reason,
      ["action"] = action,
    };

    // Above the auto-update level: the policy wants its own issue, claimed or not.
    if (updateLevel > routineMax)
    {
      var tracking = TrackingIssues(number);
      if (tracking is null) continue;
      if (tracking.Count > 0)
        excluded.Add(Exclusion(reference, $"{levelName} update, tracked by {string.Join(", ", tracking.Select(t => "#" + t.Number))}"));
      else
        items.Add(Item("untracked-major", null, $"{levelName} update with no tracking issue",
          "file a tracking issue that links this PR (needs consent or auto-approve)"));
      continue;
    }

    var claimed = (pr["assignees"]?.AsArray().Count ?? 0) > 0
      || (pr["labels"]?.AsArray().Any(l => string.Equals(l?["name"]?.GetValue<string>(), "agent-assigned", StringComparison.OrdinalIgnoreCase)) ?? false);
    // Recorded before the claimed and draft checks: the setup problem is the repository's, whoever
    // has the PR.
    var (failing, autoMergeFailing) = SplitAutoMerge(FailingChecks(pr["statusCheckRollup"] as JsonArray));
    if (autoMergeFailing.Count > 0) autoMergeFailures.Add((number, autoMergeFailing));

    if (claimed) { excluded.Add(Exclusion(reference, "assigned or agent-assigned")); continue; }
    if (pr["isDraft"]?.GetValue<bool>() == true) { excluded.Add(Exclusion(reference, "draft")); continue; }

    // Only the auto-merge check fails: the build is fine, and the setup item covers the PR.
    if (failing.Count == 0 && autoMergeFailing.Count > 0)
    {
      excluded.Add(Exclusion(reference, $"only the auto-merge check fails ({string.Join(", ", autoMergeFailing)}): a repository setup problem, see the auto-merge-setup item"));
      continue;
    }

    var idleDays = DateTimeOffset.TryParse(pr["updatedAt"]?.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var updatedAt)
      ? (int)Math.Floor((DateTimeOffset.UtcNow - updatedAt).TotalDays)
      : 0;
    if (failing.Count == 0 && idleDays <= staleDays) { healthy++; continue; }

    // Needs work: unless an open issue already covers it, it is dependency work.
    var issues = TrackingIssues(number);
    if (issues is null) continue;
    var open = issues.Where(t => t.Open).Select(t => "#" + t.Number).ToList();
    if (open.Count > 0) { excluded.Add(Exclusion(reference, $"tracked by open {string.Join(", ", open)}")); continue; }

    if (failing.Count > 0)
      items.Add(Item("failing-pr", "middle",
        $"{levelName} update, failing checks: {string.Join(", ", failing.Take(5))}",
        "open a replacement PR from the default branch that applies the bot's update and fixes the build or tests; reference the bot PR in it, and don't push to the bot's branch"));
    else
      items.Add(Item("stale-pr", "lowest",
        $"{levelName} update, not updated for {idleDays} days (limit {staleDays})",
        "find out why it didn't merge (auto-merge off, waiting on review, or conflicts), then have the bot rebase it (comment '@dependabot rebase' or tick Renovate's rebase box), merge it, or close it with a reason"));
  }

  return (listed, botPrs);
}

// ---- Auto-merge setup ------------------------------------------------------------------------

// A failing auto-merge check means the repository setting or the required checks are wrong,
// not the build: one item for the repository, naming the fix when the settings can be read.
void ScanAutoMergeSetup(string? defaultBranch)
{
  if (autoMergeFailures.Count == 0) return;

  var allowOut = Gh("api", $"repos/{repo}", "--jq", "if has(\"allow_auto_merge\") and .allow_auto_merge != null then (.allow_auto_merge | tostring) else \"unknown\" end");
  var allow = allowOut?.Trim() is "true" or "false" ? allowOut.Trim() : "unknown";
  if (allow == "unknown")
    notes.Add(allowOut is null
      ? $"couldn't read the \"Allow auto-merge\" setting ({FirstLine(lastError)})."
      : "couldn't read the \"Allow auto-merge\" setting (it usually needs admin access).");
  var required = defaultBranch is null ? "unknown" : RequiredChecks(defaultBranch);

  var prs = autoMergeFailures.OrderBy(p => p.Number).ToList();
  var refs = string.Join(", ", prs.Take(10).Select(p => "#" + p.Number)) + (prs.Count > 10 ? $" and {prs.Count - 10} more" : "");
  var checks = prs.SelectMany(p => p.Checks).Distinct().ToList();
  items.Add(new JsonObject
  {
    ["kind"] = "auto-merge-setup",
    ["rank"] = null,
    ["ref"] = "auto-merge setup",
    ["title"] = "The auto-merge workflow fails on bot PRs",
    ["prs"] = new JsonArray(prs.Select(p => (JsonNode)JsonValue.Create(p.Number)).ToArray()),
    ["checks"] = new JsonArray(checks.Select(c => (JsonNode)JsonValue.Create(c)!).ToArray()),
    ["allowAutoMerge"] = allow,
    ["requiredChecks"] = required,
    ["reason"] = $"{string.Join(", ", checks)} failing on {prs.Count} bot PR(s) ({refs}); the build itself isn't the problem",
    ["action"] = AutoMergeSetupAction(allow, required, defaultBranch ?? "the default branch"),
  });
}

// "present", "none" or "unknown": status checks required on the branch by rulesets or classic
// branch protection.
string RequiredChecks(string branch)
{
  var encoded = Uri.EscapeDataString(branch).Replace("%2F", "/");
  var rulesets = Gh("api", "--paginate", $"repos/{repo}/rules/branches/{encoded}", "--jq",
    "[.[] | select(.type == \"required_status_checks\") | (.parameters.required_status_checks // []) | length] | add // 0");
  var classic = Gh("api", $"repos/{repo}/branches/{encoded}", "--jq",
    ".protection.required_status_checks // {} | if (.enforcement_level // \"off\") == \"off\" then 0 else ((.contexts // []) + ((.checks // []) | map(.context)) | unique | length) end");
  if (rulesets is null || classic is null)
  {
    notes.Add($"couldn't read the required status checks on '{branch}' ({FirstLine(lastError)}).");
    return "unknown";
  }
  var total = Lines(rulesets).Sum(l => int.TryParse(l, out var n) ? n : 0) + (int.TryParse(classic.Trim(), out var c) ? c : 0);
  return total > 0 ? "present" : "none";
}

// ---- Dependabot alerts -----------------------------------------------------------------------

void ScanAlerts(List<(int Number, List<Update> Updates)> botPrs)
{
  var output = Gh("api", $"repos/{repo}/dependabot/alerts?state=open&per_page=100", "--paginate",
    "--jq", ".[] | {number, html_url, created_at, severity: .security_advisory.severity, ghsa: .security_advisory.ghsa_id, summary: .security_advisory.summary, package: .dependency.package.name, ecosystem: .dependency.package.ecosystem, manifest: .dependency.manifest_path} | @json");
  if (output is null)
  {
    notes.Add(lastError.Contains("disabled", StringComparison.OrdinalIgnoreCase)
      ? "Dependabot alerts are disabled for this repository; alerts were not checked."
      : $"could not read Dependabot alerts ({FirstLine(lastError)}); alerts were not checked. Reading them needs admin or security-manager access, or the security_events scope.");
    return;
  }

  string[] severityOrder = ["critical", "high", "medium", "low"];
  var alerts = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Select(line => JsonNode.Parse(line)!)
    .ToList();

  // One item per vulnerable package in each manifest, ranked by its worst alert.
  foreach (var group in alerts.GroupBy(a => (
    Ecosystem: a["ecosystem"]?.GetValue<string>() ?? "?",
    Package: a["package"]?.GetValue<string>() ?? "?",
    Manifest: a["manifest"]?.GetValue<string>() ?? "?")))
  {
    var severities = group.Select(a => a["severity"]?.GetValue<string>()?.ToLowerInvariant() ?? "unknown").ToList();
    var worst = severityOrder.FirstOrDefault(severities.Contains) ?? "unknown";
    var rank = worst switch { "critical" => "top", "high" => "second", _ => "middle" };
    var numbers = group.Select(a => a["number"]!.GetValue<int>()).OrderBy(n => n).ToList();
    var reference = numbers.Count == 1 ? $"alert {numbers[0]}" : $"alerts {string.Join(", ", numbers)}";

    var fixingPrs = botPrs
      .Where(p => p.Updates.Any(u => string.Equals(u.Package, group.Key.Package, StringComparison.OrdinalIgnoreCase)))
      .Select(p => p.Number)
      .ToList();
    var fixingNote = fixingPrs.Count == 0 ? "" : $"; bot PR {string.Join(", ", fixingPrs.Select(n => "#" + n))} updates this package";

    items.Add(new JsonObject
    {
      ["kind"] = "alert",
      ["rank"] = rank,
      ["ref"] = reference,
      ["alerts"] = new JsonArray(numbers.Select(n => (JsonNode)JsonValue.Create(n)).ToArray()),
      ["title"] = $"{group.Key.Package} ({group.Key.Ecosystem}) in {group.Key.Manifest}",
      ["url"] = group.First()["html_url"]?.GetValue<string>(),
      ["severity"] = worst,
      ["fixingPrs"] = new JsonArray(fixingPrs.Select(n => (JsonNode)JsonValue.Create(n)).ToArray()),
      ["createdAt"] = group.Min(a => a["created_at"]?.GetValue<string>()),
      ["reason"] = $"{numbers.Count} open security alert(s), worst {worst}{fixingNote}",
      ["action"] = fixingPrs.Count > 0
        ? "get the bot PR that updates this package merged (fix it if it is failing), then confirm the alerts close"
        : "update or replace the vulnerable package, then open a PR",
      // The advisory text describes the vulnerability: never copy it into an issue or PR.
      ["summary"] = string.Join(" | ", group.Select(a => a["summary"]?.GetValue<string>()).Where(s => s is not null).Distinct()),
    });
  }
}

// ---- Update configuration --------------------------------------------------------------------

void ScanConfig(string? defaultBranch, bool botPrsListed, int botPrCount)
{
  var refQuery = defaultBranch is null ? "" : "?ref=" + Uri.EscapeDataString(defaultBranch);
  var root = Gh("api", $"repos/{repo}/contents/{refQuery}", "--jq", ".[].name");
  if (root is null)
  {
    notes.Add($"could not read the default branch's files ({FirstLine(lastError)}); update configuration was not checked.");
    return;
  }
  var paths = Lines(root).ToHashSet(StringComparer.Ordinal);
  foreach (var folder in new[] { ".github", ".gitlab" })
  {
    if (!paths.Contains(folder)) continue;
    var inner = Gh("api", $"repos/{repo}/contents/{folder}{refQuery}", "--jq", ".[].name");
    if (inner is not null) foreach (var name in Lines(inner)) paths.Add($"{folder}/{name}");
  }

  string[] configFiles =
  [
    ".github/dependabot.yml", ".github/dependabot.yaml",
    "renovate.json", "renovate.json5", ".renovaterc", ".renovaterc.json", ".renovaterc.json5",
    ".github/renovate.json", ".github/renovate.json5", ".gitlab/renovate.json", ".gitlab/renovate.json5",
  ];
  var found = configFiles.FirstOrDefault(paths.Contains);
  if (found is null && paths.Contains("package.json"))
  {
    var packageJson = Gh("api", $"repos/{repo}/contents/package.json{refQuery}", "-H", "Accept: application/vnd.github.raw");
    if (packageJson is not null && packageJson.Contains("\"renovate\"", StringComparison.Ordinal)) found = "package.json";
  }
  if (found is not null) return;

  if (botPrCount > 0)
  {
    notes.Add("no Dependabot or Renovate file found, but bot PRs are open: assuming the bot is configured elsewhere (for example an organization preset).");
    return;
  }
  if (!botPrsListed)
  {
    notes.Add("no Dependabot or Renovate file found, but bot PRs couldn't be listed; not reporting missing configuration.");
    return;
  }

  items.Add(new JsonObject
  {
    ["kind"] = "no-config",
    ["rank"] = "lowest",
    ["ref"] = "update config",
    ["title"] = "No Dependabot or Renovate configuration",
    ["reason"] = "nothing opens dependency update PRs for this repository",
    ["action"] = "propose /workflow:setup-dependency-updates, which adds Dependabot configuration that groups routine updates and opens each update above the auto-update level as its own PR, plus auto-merge for the routine ones",
  });
}

// ---- Helpers ---------------------------------------------------------------------------------

void Emit()
{
  var result = new JsonObject
  {
    ["repository"] = repo,
    ["visibility"] = visibility,
    ["autoUpdateLevel"] = level,
    ["stalePrDays"] = staleDays,
    ["items"] = items,
    ["excluded"] = excluded,
    ["healthy"] = healthy,
    ["notes"] = new JsonArray(notes.Select(n => (JsonNode)JsonValue.Create(n)!).ToArray()),
  };
  Console.OutputEncoding = Encoding.UTF8;
  Console.WriteLine(result.ToJsonString(new JsonSerializerOptions
  {
    WriteIndented = true,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
  }));
}

static JsonObject Exclusion(string reference, string reason) => new() { ["ref"] = reference, ["reason"] = reason };

static string LevelName(int value) => value switch { 1 => "patch", 2 => "minor", 3 => "major", _ => "unrecognized-version" };

static string FirstLine(string text) =>
  text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "unknown error";

static IEnumerable<string> Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

// Each update the PR makes, from the title ("Bump X from 1 to 2"), Dependabot body lines
// ("Bumps/Updates/Updated [X](...) from 1 to 2"), and Renovate's table rows ("`^1.0.0` -> `^2.0.0`").
// Release notes are skipped: anything inside <details>, and everything after a "### Release
// Notes" heading or a "---" rule.
static List<Update> ParseUpdates(string title, string body)
{
  var found = new List<Update>();
  var fromTo = new Regex(@"^(?:\S+\([^)]*\):\s*)?(?:Bumps?|Updates?|Updated)\s+(?:the\s+\S+\s+group\s+.*?\s+)?\[?(?<pkg>[^\]\s]+?)\]?(?:\([^)]*\))?\s+(?:requirement\s+)?from\s+`?(?<from>[^\s`]+?)`?\s+to\s+`?(?<to>[^\s`]+?)`?\.?(?:\s|$)", RegexOptions.IgnoreCase);
  var arrow = new Regex(@"`(?<from>[^`]+)`\s*(?:->|→)\s*`(?<to>[^`]+)`");
  var markdownLink = new Regex(@"\[(?<text>[^\]]+)\]\([^)]*\)");

  void Add(string package, string from, string to)
  {
    var update = new Update(package.Trim('`', ' '), from, to, Compare(from, to));
    if (!found.Contains(update)) found.Add(update);
  }

  var titleMatch = fromTo.Match(title.Trim());
  if (titleMatch.Success) Add(titleMatch.Groups["pkg"].Value, titleMatch.Groups["from"].Value, titleMatch.Groups["to"].Value);

  var detailsDepth = 0;
  foreach (var raw in body.Split('\n'))
  {
    var line = raw.Trim();
    if (line.StartsWith("### Release Notes", StringComparison.OrdinalIgnoreCase) || line == "---") break;
    detailsDepth += Regex.Matches(line, "<details", RegexOptions.IgnoreCase).Count;
    detailsDepth -= Regex.Matches(line, "</details>", RegexOptions.IgnoreCase).Count;
    if (detailsDepth > 0 || line.Contains("</details>", StringComparison.OrdinalIgnoreCase)) { detailsDepth = Math.Max(detailsDepth, 0); continue; }

    var m = fromTo.Match(line);
    if (m.Success) { Add(m.Groups["pkg"].Value, m.Groups["from"].Value, m.Groups["to"].Value); continue; }

    if (line.StartsWith('|'))
    {
      var a = arrow.Match(line);
      if (!a.Success) continue;
      var firstCell = line.Trim('|').Split('|')[0];
      var link = markdownLink.Match(firstCell);
      Add(link.Success ? link.Groups["text"].Value : firstCell.Trim(), a.Groups["from"].Value, a.Groups["to"].Value);
    }
  }

  return found;
}

// 1 = patch, 2 = minor, 3 = major, 4 = unreadable. The first numeric component that differs
// sets the level. Range operators (^ ~ = < > and spaces) and a leading v are ignored; a version
// that isn't dotted numbers after that can't be compared, except a digest pin.
static int Compare(string from, string to)
{
  static int[]? Parts(string v)
  {
    var core = v.Trim().TrimEnd('.').TrimStart('^', '~', '=', '<', '>', ' ', 'v', 'V').Split('-', '+')[0];
    if (core.Length == 0) return null;
    var pieces = core.Split('.');
    var numbers = new int[pieces.Length];
    for (var i = 0; i < pieces.Length; i++)
      if (!int.TryParse(pieces[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i])) return null;
    return numbers;
  }

  // A digest pin moving to a newer digest of the same tag (Renovate's pinDigests) is routine.
  static bool IsDigest(string v) => Regex.IsMatch(v.Trim(), @"^(sha256:)?[0-9a-f]{7,64}$");
  if (IsDigest(from) && IsDigest(to)) return 1;

  var a = Parts(from);
  var b = Parts(to);
  if (a is null || b is null) return 4;
  for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
  {
    var x = i < a.Length ? a[i] : 0;
    var y = i < b.Length ? b[i] : 0;
    if (x != y) return i == 0 ? 3 : i == 1 ? 2 : 1;
  }
  return 1; // same numbers (only a pre-release tag changed): treat as a patch
}

// An auto-merge check, such as the shared workflow's "automerge / automerge". Matched on the
// check name only: a build job in a workflow that is also named for auto-merge is still a build.
static bool IsAutoMergeCheck(string name) => Regex.IsMatch(name, "auto[-_ ]?merge", RegexOptions.IgnoreCase);

static (List<string> Other, List<string> AutoMerge) SplitAutoMerge(List<string> failing) =>
  (failing.Where(f => !IsAutoMergeCheck(f)).ToList(), failing.Where(IsAutoMergeCheck).ToList());

// What to change so the auto-merge workflow passes. allow: "true", "false" or "unknown";
// required: "present", "none" or "unknown".
static string AutoMergeSetupAction(string allow, string required, string branch)
{
  var fixes = new List<string>();
  if (allow == "false") fixes.Add("turn on \"Allow auto-merge\" (Settings > General > Pull Requests, or `gh repo edit --enable-auto-merge`)");
  if (required == "none") fixes.Add($"require at least one status check on '{branch}' (a ruleset or branch protection), so auto-merge waits for the build");
  // The workflow runs only when a PR is opened or updated, so a fixed setting needs a re-run.
  const string Rerun = "then re-run the failed auto-merge job on each listed PR (\"Re-run failed jobs\" on its Checks tab), or comment '@dependabot rebase'. Don't fix the PRs themselves";
  if (fixes.Count > 0)
    return "a repository admin should " + string.Join(", and ", fixes) + "; " + Rerun;
  if (allow == "unknown" || required == "unknown")
    return $"check that \"Allow auto-merge\" is on (needs admin access to see) and that '{branch}' requires at least one status check; fix whichever isn't, {Rerun}. If both already are, read the failing run's log";
  return "both settings look right: re-run the failed auto-merge job on one listed PR, in case the settings were fixed after it ran. If it fails again, read its log (for example missing workflow permissions, or a PR that can't be merged)";
}

static List<string> FailingChecks(JsonArray? rollup)
{
  var failing = new List<string>();
  if (rollup is null) return failing;
  string[] badConclusions = ["FAILURE", "TIMED_OUT", "STARTUP_FAILURE", "ACTION_REQUIRED"];
  string[] badStates = ["FAILURE", "ERROR"];
  foreach (var check in rollup)
  {
    var conclusion = check?["conclusion"]?.GetValue<string>() ?? "";
    var state = check?["state"]?.GetValue<string>() ?? "";
    if (badConclusions.Contains(conclusion) || badStates.Contains(state))
      failing.Add(check?["name"]?.GetValue<string>() ?? check?["context"]?.GetValue<string>() ?? "unnamed check");
  }
  return failing.Distinct().ToList();
}

// Issues (not PRs) in this repository that cross-reference the PR, open or closed. Null when
// the timeline can't be read; the PR is then left out with a note.
List<(int Number, bool Open)>? TrackingIssues(int number)
{
  var output = Gh("api", $"repos/{repo}/issues/{number}/timeline?per_page=100", "--paginate", "--jq",
    ".[] | select(.event == \"cross-referenced\") | .source.issue | select(.pull_request == null) | \"\\(.number)\\t\\(.state)\\t\\(.repository_url)\"");
  if (output is null)
  {
    notes.Add($"could not read the timeline of PR #{number} ({FirstLine(lastError)}); it was left out.");
    return null;
  }
  var result = new List<(int, bool)>();
  foreach (var line in Lines(output))
  {
    var parts = line.Split('\t');
    if (parts.Length < 3 || !parts[2].EndsWith("/repos/" + repo, StringComparison.OrdinalIgnoreCase)) continue;
    if (int.TryParse(parts[0], out var n) && !result.Any(r => r.Item1 == n)) result.Add((n, parts[1] == "open"));
  }
  return result;
}

string? Gh(params string[] arguments)
{
  var info = new ProcessStartInfo("gh")
  {
    RedirectStandardOutput = true,
    RedirectStandardError = true,
    UseShellExecute = false,
    StandardOutputEncoding = Encoding.UTF8,
    StandardErrorEncoding = Encoding.UTF8,
  };
  foreach (var a in arguments) info.ArgumentList.Add(a);
  try
  {
    using var process = Process.Start(info)!;
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    if (!process.WaitForExit(TimeSpan.FromSeconds(90)))
    {
      process.Kill(entireProcessTree: true);
      lastError = "gh timed out after 90 seconds";
      return null;
    }
    if (process.ExitCode == 0) return stdout.Result;
    lastError = stderr.Result + stdout.Result;
    return null;
  }
  catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
  {
    lastError = ex.Message;
    return null;
  }
}

// Offline checks of title and body parsing against real Dependabot and Renovate formats.
static int SelfTest()
{
  var failures = 0;
  void Check(string name, string title, string body, params (string Package, string Level)[] expected)
  {
    var actual = ParseUpdates(title, body).Select(u => (u.Package, LevelName(u.Level))).ToArray();
    if (actual.SequenceEqual(expected)) return;
    failures++;
    Console.Error.WriteLine($"FAIL {name}: expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}]");
  }

  Check("dependabot title", "Bump MessagePack from 3.1.12 to 4.0.0", "", ("MessagePack", "major"));
  Check("conventional prefix", "chore(deps): bump lodash from 4.17.20 to 4.17.21", "", ("lodash", "patch"));
  Check("actions major", "Bump actions/checkout from 6 to 7", "", ("actions/checkout", "major"));
  Check("requirement", "Update requests requirement from ~=2.28 to ~=2.31", "", ("requests", "minor"));
  Check("grouped body",
    "Bump the microsoft-packages group with 2 updates",
    "Updated [A.B](https://example.com) from 11.0.0 to 11.0.1.\n\n<details>\n<summary>Release notes</summary>\nUpdates `Evil` from 1.0.0 to 9.0.0\n</details>\n\nUpdated [C.D](https://example.com) from 1.2.0 to 1.3.0.",
    ("A.B", "patch"), ("C.D", "minor"));
  Check("grouped backticks", "Bump the npm_and_yarn group with 1 update", "Updates `ws` from 8.0.0 to 8.17.1", ("ws", "minor"));
  Check("renovate range table",
    "fix(deps): update dependency express to v5",
    "| Package | Change | Age |\n|---|---|---|\n| [express](https://expressjs.com) | [`^4.21.0` -> `^5.0.0`](https://renovatebot.com/diffs) | ![age](x) |\n\n### Release Notes\n| [evil](x) | `1.0.0` -> `9.0.0` |",
    ("express", "major"));
  Check("renovate arrow", "chore(deps): update node", "| node | `20.11.0` → `20.12.1` |", ("node", "minor"));
  Check("renovate digest", "chore(deps): pin dependencies", "| actions/setup-node | `v4` -> `abc1234` |", ("actions/setup-node", "unrecognized-version"));
  Check("digest to digest", "chore(deps): update actions/cache digest", "| actions/cache | `0c45773` -> `1bd1e32` |", ("actions/cache", "patch"));
  Check("release-notes rule", "Bump x", "---\nUpdates `y` from 1.0.0 to 2.0.0", []);

  void Expect(string name, bool ok)
  {
    if (ok) return;
    failures++;
    Console.Error.WriteLine($"FAIL {name}");
  }

  // Failing checks from a statusCheckRollup, split into auto-merge checks and the rest.
  var rollup = JsonNode.Parse("""
    [
      {"__typename": "CheckRun", "name": "automerge / automerge", "workflowName": "Dependabot Auto-Merge", "conclusion": "FAILURE"},
      {"__typename": "CheckRun", "name": "build", "workflowName": "CI", "conclusion": "FAILURE"},
      {"__typename": "CheckRun", "name": "test", "workflowName": "CI", "conclusion": "SUCCESS"},
      {"__typename": "StatusContext", "context": "ci/legacy", "state": "ERROR"}
    ]
    """) as JsonArray;
  var (other, autoMerge) = SplitAutoMerge(FailingChecks(rollup));
  Expect("split: build checks", other.SequenceEqual(["build", "ci/legacy"]));
  Expect("split: auto-merge checks", autoMerge.SequenceEqual(["automerge / automerge"]));
  var (onlyOther, onlyAutoMerge) = SplitAutoMerge(FailingChecks(JsonNode.Parse(
    """[{"name": "automerge", "conclusion": "FAILURE"}, {"name": "build", "workflowName": "CI", "conclusion": "SUCCESS"}]""") as JsonArray));
  Expect("split: only auto-merge failing", onlyOther.Count == 0 && onlyAutoMerge.SequenceEqual(["automerge"]));

  Expect("check: shared workflow", IsAutoMergeCheck("automerge / automerge"));
  Expect("check: spaced name", IsAutoMergeCheck("Auto merge"));
  Expect("check: hyphenated name", IsAutoMergeCheck("dependabot-auto-merge"));
  Expect("check: build isn't", !IsAutoMergeCheck("build"));
  Expect("check: merge queue isn't", !IsAutoMergeCheck("merge-queue-check"));
  // A build job in a workflow named for auto-merge is still a build failure.
  var (combinedOther, combinedAutoMerge) = SplitAutoMerge(FailingChecks(JsonNode.Parse(
    """[{"name": "build", "workflowName": "Build and auto-merge", "conclusion": "FAILURE"}, {"name": "automerge", "workflowName": "Build and auto-merge", "conclusion": "SKIPPED"}]""") as JsonArray));
  Expect("split: combined workflow's build", combinedOther.SequenceEqual(["build"]) && combinedAutoMerge.Count == 0);

  var off = AutoMergeSetupAction("false", "present", "main");
  Expect("action: setting off", off.Contains("Allow auto-merge") && !off.Contains("require at least one") && off.Contains("re-run"));
  var none = AutoMergeSetupAction("true", "none", "main");
  Expect("action: no required checks", none.Contains("require at least one status check on 'main'") && !none.Contains("turn on"));
  var both = AutoMergeSetupAction("false", "none", "main");
  Expect("action: both", both.Contains("turn on") && both.Contains("require at least one"));
  var unknown = AutoMergeSetupAction("unknown", "present", "main");
  Expect("action: unknown", unknown.StartsWith("check that", StringComparison.Ordinal) && unknown.Contains("re-run"));
  Expect("action: settings fine", AutoMergeSetupAction("true", "present", "main").StartsWith("both settings look right", StringComparison.Ordinal));

  Console.WriteLine(failures == 0 ? "self-test: all checks passed" : $"self-test: {failures} failed");
  return failures == 0 ? 0 : 1;
}

record Update(string Package, string From, string To, int Level);
