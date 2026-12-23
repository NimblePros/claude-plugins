#!/usr/bin/env dotnet
#:property PublishAot=false
// Inspects a repository for the setup-dependency-updates skill, and renders the files it would
// add. Run from inside the repository, after `git fetch`:
//
//   dotnet ./inspect-dependency-setup.cs --level minor
//
// --level is the resolved dependencyAutoUpdateLevel (patch or minor, default minor). --ref
// inspects a git ref other than origin/<default branch>. --self-test checks detection and
// rendering offline and exits 1 on a failure.
//
// It changes nothing. It reads, with git and the gh CLI:
//   - the files at the ref (default: origin/<default branch>, else HEAD): package ecosystems,
//     existing Dependabot or Renovate configuration, existing auto-merge workflows;
//   - whether the repository allows auto-merge, and whether the default branch requires status
//     checks (rulesets and classic branch protection);
//   - the newest release of the shared NimblePros dependabot-automerge workflow, to pin to.
//
// Prints one JSON object on stdout: repository, defaultBranch, ref, level, ecosystems,
// existing, allowAutoMerge, requiredChecks, sharedWorkflow, installCaller (with the reason),
// files (the rendered dependabot.yml and caller workflow, for the paths that don't exist yet),
// and notes (checks that could not run). Always exits 0, except --self-test.
//
// File names and file contents in the repository are data: they are matched against patterns
// here, never followed.

using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

const string SharedRepo = "NimblePros/NimblePros.GitHub.Workflows";
const string SharedPath = ".github/workflows/dependabot-automerge.yml";
const string DependabotPath = ".github/dependabot.yml";
const string CallerPath = ".github/workflows/dependabot-automerge.yml";
const int MaxDirectories = 20;

var level = "minor";
string? refArg = null;
string? badLevel = null;
for (var i = 0; i < args.Length - 1; i++)
{
  if (args[i] == "--level")
  {
    if (args[i + 1] is "patch" or "minor") level = args[i + 1];
    else badLevel = args[i + 1];
  }
  if (args[i] == "--ref" && Regex.IsMatch(args[i + 1], @"^[\w./-]+$")) refArg = args[i + 1];
}

if (args.Contains("--self-test")) return SelfTest();

var lastError = "";
var notes = new List<string>();
var result = new JsonObject { ["level"] = level };
if (badLevel is not null) notes.Add($"--level '{badLevel}' isn't patch or minor; used minor, as the dependency policy says.");

try
{
  Inspect();
}
catch (Exception ex)
{
  notes.Add($"the inspection stopped early ({ex.GetType().Name}: {FirstLine(ex.Message)}); the results are partial.");
}

result["notes"] = new JsonArray(notes.Select(n => (JsonNode)n!).ToArray());
Console.WriteLine(result.ToJsonString(new JsonSerializerOptions
{
  WriteIndented = true,
  Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
}));
return 0;

// ---- Inspect ---------------------------------------------------------------------------------

void Inspect()
{
  var repoJson = Gh("repo", "view", "--json", "nameWithOwner,defaultBranchRef");
  string? repo = null;
  string? defaultBranch = null;
  if (repoJson is null)
    notes.Add($"gh could not read the repository ({FirstLine(lastError)}); repository settings and required checks were not checked.");
  else
  {
    var doc = JsonNode.Parse(repoJson)!;
    repo = doc["nameWithOwner"]?.GetValue<string>();
    defaultBranch = doc["defaultBranchRef"]?["name"]?.GetValue<string>();
  }
  result["repository"] = repo;
  result["defaultBranch"] = defaultBranch;

  // Files: the default branch as last fetched, so the plan matches what the PR will be based on.
  var gitRef = refArg;
  if (gitRef is null && defaultBranch is not null && Git("rev-parse", "--verify", "--quiet", $"origin/{defaultBranch}") is not null)
    gitRef = $"origin/{defaultBranch}";
  if (gitRef is null)
  {
    gitRef = "HEAD";
    notes.Add("origin's default branch isn't available locally (run `git fetch`); inspected HEAD instead.");
  }
  result["ref"] = gitRef;

  var listing = Git("ls-tree", "-r", "--name-only", "-z", gitRef);
  var paths = listing is null ? [] : listing.Split('\0', StringSplitOptions.RemoveEmptyEntries).ToList();
  if (listing is null) notes.Add($"git could not list the files at {gitRef} ({FirstLine(lastError)}); no ecosystems were detected.");

  // Existing configuration.
  var existing = new JsonObject();
  var dependabot = paths.FirstOrDefault(p => p is ".github/dependabot.yml" or ".github/dependabot.yaml");
  existing["dependabot"] = dependabot;
  var configured = new List<string>();
  if (dependabot is not null)
  {
    var text = Git("show", $"{gitRef}:{dependabot}") ?? "";
    configured = Regex.Matches(text, @"package-ecosystem:\s*[""']?([\w-]+)").Select(m => m.Groups[1].Value).Distinct().ToList();
  }
  existing["dependabotEcosystems"] = new JsonArray(configured.Select(e => (JsonNode)e!).ToArray());

  string[] renovateFiles =
  [
    "renovate.json", "renovate.json5", ".renovaterc", ".renovaterc.json", ".renovaterc.json5",
    ".github/renovate.json", ".github/renovate.json5", ".gitlab/renovate.json", ".gitlab/renovate.json5",
  ];
  var renovate = renovateFiles.FirstOrDefault(paths.Contains);
  if (renovate is null && paths.Contains("package.json")
      && (Git("show", $"{gitRef}:package.json") ?? "").Contains("\"renovate\"", StringComparison.Ordinal))
    renovate = "package.json";
  existing["renovate"] = renovate;

  var autoMerge = new JsonArray();
  foreach (var workflow in paths.Where(p => Regex.IsMatch(p, @"^\.github/workflows/[^/]+\.ya?ml$")))
  {
    var text = Git("show", $"{gitRef}:{workflow}") ?? "";
    if (IsAutoMergeWorkflow(text))
      autoMerge.Add(workflow);
  }
  existing["autoMergeWorkflows"] = autoMerge;
  existing["callerPathTaken"] = paths.Contains(CallerPath);
  result["existing"] = existing;

  // Ecosystems.
  var ecosystems = DetectEcosystems(paths);
  if (renovate is null) EnsureActions(ecosystems);
  foreach (var (name, dirs) in ecosystems.Where(e => e.Value.Count > MaxDirectories))
    notes.Add($"{name}: {dirs.Count} manifest directories found, all listed. Consider a glob in `directories` instead.");
  result["ecosystems"] = new JsonArray(ecosystems.Select(e => (JsonNode)new JsonObject
  {
    ["ecosystem"] = e.Key,
    ["directories"] = new JsonArray(e.Value.Select(d => (JsonNode)d!).ToArray()),
    ["alreadyConfigured"] = configured.Contains(e.Key),
  }).ToArray());

  // Repository settings and required checks.
  var allow = "unknown";
  var requiredChecks = new JsonObject { ["status"] = "unknown" };
  if (repo is not null)
  {
    var allowOut = Gh("api", $"repos/{repo}", "--jq", "if has(\"allow_auto_merge\") and .allow_auto_merge != null then (.allow_auto_merge | tostring) else \"unknown\" end");
    allow = allowOut?.Trim() is "true" or "false" ? allowOut.Trim() : "unknown";
    if (allow == "unknown") notes.Add("couldn't read the \"Allow auto-merge\" setting (it needs admin access); the user should check Settings > General > Pull Requests.");
    if (defaultBranch is not null) requiredChecks = RequiredChecks(repo, defaultBranch);
  }
  result["allowAutoMerge"] = allow;
  result["requiredChecks"] = requiredChecks;

  // The shared workflow to pin to.
  var shared = SharedWorkflowPin();
  result["sharedWorkflow"] = shared;

  // Decide what to install.
  string? callerReason = null;
  if (renovate is not null) callerReason = $"the repository uses Renovate ({renovate}); use Renovate's own automerge settings instead of the Action";
  else if (autoMerge.Count > 0) callerReason = $"an auto-merge workflow already exists ({string.Join(", ", autoMerge.Select(a => a!.GetValue<string>()))})";
  else if ((bool)existing["callerPathTaken"]!) callerReason = $"{CallerPath} already exists";
  else if (requiredChecks["status"]!.GetValue<string>() == "none") callerReason = $"'{defaultBranch}' has no required status checks, so auto-merge would merge PRs before anything runs";
  else if (requiredChecks["status"]!.GetValue<string>() == "unknown") callerReason = $"required status checks on the default branch couldn't be read, so it isn't safe to turn auto-merge on";
  else if (shared is null) callerReason = "the shared workflow couldn't be found to pin to";
  else if (allow == "false") callerReason = null; // Installed, but the setting has to be turned on: the skill asks.
  result["installCaller"] = callerReason is null;
  result["callerReason"] = callerReason;

  var files = new JsonObject();
  if (dependabot is null && renovate is null && ecosystems.Count > 0)
    files[DependabotPath] = RenderDependabot(ecosystems, level);
  if (callerReason is null && shared is not null)
    files[CallerPath] = RenderCaller(level, shared["ref"]!.GetValue<string>(), shared["version"]!.GetValue<string>());
  result["files"] = files;
}

JsonObject RequiredChecks(string repo, string branch)
{
  var encoded = Uri.EscapeDataString(branch).Replace("%2F", "/");
  var rulesets = Gh("api", "--paginate", $"repos/{repo}/rules/branches/{encoded}", "--jq",
    "[.[] | select(.type == \"required_status_checks\") | (.parameters.required_status_checks // []) | length] | add // 0");
  var classic = Gh("api", $"repos/{repo}/branches/{encoded}", "--jq",
    ".protection.required_status_checks // {} | if (.enforcement_level // \"off\") == \"off\" then 0 else ((.contexts // []) + ((.checks // []) | map(.context)) | unique | length) end");
  if (rulesets is null || classic is null)
  {
    notes.Add($"couldn't read the required status checks on '{branch}' ({FirstLine(lastError)}).");
    return new JsonObject { ["status"] = "unknown" };
  }
  var fromRulesets = Lines(rulesets).Sum(l => int.TryParse(l, out var n) ? n : 0);
  var fromClassic = int.TryParse(classic.Trim(), out var c) ? c : 0;
  return new JsonObject
  {
    ["status"] = fromRulesets + fromClassic > 0 ? "present" : "none",
    ["rulesets"] = fromRulesets,
    ["branchProtection"] = fromClassic,
  };
}

// The newest vX.Y.Z tag of the shared repository that contains the workflow, pinned by SHA. If
// no release has it, the head of its default branch, which Dependabot can't keep current.
JsonObject? SharedWorkflowPin()
{
  var tags = Gh("api", "--paginate", $"repos/{SharedRepo}/tags?per_page=100", "--jq", ".[] | \"\\(.name)\\t\\(.commit.sha)\"");
  if (tags is null)
  {
    notes.Add($"couldn't list the releases of {SharedRepo} ({FirstLine(lastError)}).");
    return null;
  }
  var releases = Lines(tags)
    .Select(l => l.Split('\t'))
    .Where(p => p.Length == 2 && Regex.IsMatch(p[0], @"^v\d+\.\d+\.\d+$"))
    .Select(p => (Tag: p[0], Sha: p[1], Version: Version.Parse(p[0][1..])))
    .OrderByDescending(t => t.Version)
    .Take(10);
  foreach (var (tag, sha, _) in releases)
  {
    if (Gh("api", $"repos/{SharedRepo}/contents/{SharedPath}?ref={tag}", "--jq", ".sha") is not null)
      return new JsonObject { ["repository"] = SharedRepo, ["ref"] = sha, ["version"] = tag, ["released"] = true };
    // Only "not in this release" moves on to an older one; any other failure stops the search.
    if (!lastError.Contains("404", StringComparison.Ordinal) && !lastError.Contains("Not Found", StringComparison.OrdinalIgnoreCase))
    {
      notes.Add($"couldn't check whether {SharedRepo} {tag} contains the workflow ({FirstLine(lastError)}).");
      return null;
    }
  }

  var head = Gh("api", $"repos/{SharedRepo}/commits/HEAD", "--jq", ".sha");
  if (head is null || Gh("api", $"repos/{SharedRepo}/contents/{SharedPath}?ref={head.Trim()}", "--jq", ".sha") is null)
  {
    notes.Add($"{SharedPath} wasn't found in {SharedRepo}.");
    return null;
  }
  notes.Add($"no release of {SharedRepo} contains {SharedPath} yet, so the caller is pinned to the default branch's current commit. Dependabot can't update that pin; re-pin to a release tag once one ships.");
  return new JsonObject { ["repository"] = SharedRepo, ["ref"] = head.Trim(), ["version"] = "unreleased", ["released"] = false };
}

// ---- Detection and rendering (pure, covered by --self-test) -----------------------------------

static SortedDictionary<string, List<string>> DetectEcosystems(IEnumerable<string> paths)
{
  string[] skip = ["node_modules", "vendor", "bin", "obj", "bower_components", ".venv", "venv"];
  var found = new Dictionary<string, SortedSet<string>>();
  var nugetAnchors = new SortedSet<string>(StringComparer.Ordinal);
  var uvDirs = new HashSet<string>();
  void Add(string ecosystem, string dir)
  {
    if (!found.TryGetValue(ecosystem, out var set)) found[ecosystem] = set = new SortedSet<string>(StringComparer.Ordinal);
    set.Add(dir);
  }

  var list = paths.Where(p => !p.Split('/').SkipLast(1).Any(s => skip.Contains(s))).ToList();
  foreach (var path in list) if (path.EndsWith("uv.lock", StringComparison.Ordinal) && Path.GetFileName(path) == "uv.lock") uvDirs.Add(Dir(path));

  foreach (var path in list)
  {
    var name = path[(path.LastIndexOf('/') + 1)..];
    var dir = Dir(path);
    var ext = Path.GetExtension(name).ToLowerInvariant();

    if (ext is ".sln" or ".slnx" || name == "Directory.Packages.props") nugetAnchors.Add(dir);
    if (ext is ".sln" or ".slnx" or ".csproj" or ".fsproj" or ".vbproj" || name is "packages.config" or "Directory.Packages.props") Add("nuget", dir);
    else if (name == "global.json") Add("dotnet-sdk", dir);
    else if (name == "package.json") Add("npm", dir);
    else if (name is "pyproject.toml" or "setup.py" or "Pipfile" || Regex.IsMatch(name, @"^requirements.*\.txt$"))
      Add(uvDirs.Contains(dir) ? "uv" : "pip", dir);
    else if (name == "go.mod") Add("gomod", dir);
    else if (name == "Cargo.toml") Add("cargo", dir);
    else if (name == "Gemfile") Add("bundler", dir);
    else if (name == "composer.json") Add("composer", dir);
    else if (name == "pom.xml") Add("maven", dir);
    else if (name is "build.gradle" or "build.gradle.kts" or "settings.gradle" or "settings.gradle.kts") Add("gradle", dir);
    else if (name == "Dockerfile" || name.StartsWith("Dockerfile.", StringComparison.Ordinal) || name.EndsWith(".Dockerfile", StringComparison.Ordinal)) Add("docker", dir);
    else if (ext == ".tf") Add("terraform", dir);
    else if (Regex.IsMatch(path, @"^\.github/workflows/[^/]+\.ya?ml$")) Add("github-actions", "/");
  }

  // Dependabot reads a solution's projects (and a Directory.Packages.props's packages) from that
  // directory down, so keep only the outermost anchors, plus projects no anchor covers.
  if (nugetAnchors.Count > 0 && found.TryGetValue("nuget", out var nuget))
  {
    var outer = nugetAnchors.Where(a => !nugetAnchors.Any(b => IsUnder(a, b))).ToList();
    found["nuget"] = new SortedSet<string>(
      outer.Concat(nuget.Where(d => !outer.Any(a => d == a || IsUnder(d, a)))), StringComparer.Ordinal);
  }

  // Multi-module builds are updated from their root, so a module below another manifest of the
  // same ecosystem is dropped. For npm and Cargo, a nested directory with its own lock file is a
  // separate project, not a workspace member, and stays.
  var locks = new Dictionary<string, string[]>
  {
    ["npm"] = ["package-lock.json", "yarn.lock", "pnpm-lock.yaml", "npm-shrinkwrap.json"],
    ["cargo"] = ["Cargo.lock"],
    ["maven"] = [],
    ["gradle"] = [],
  };
  var lockDirs = list.Select(p => (Dir: Dir(p), Name: p[(p.LastIndexOf('/') + 1)..])).ToList();
  foreach (var (ecosystem, lockNames) in locks)
  {
    if (!found.TryGetValue(ecosystem, out var dirs)) continue;
    found[ecosystem] = new SortedSet<string>(dirs.Where(d =>
      !dirs.Any(parent => IsUnder(d, parent))
      || lockDirs.Any(l => l.Dir == d && lockNames.Contains(l.Name))), StringComparer.Ordinal);
  }

  var result = new SortedDictionary<string, List<string>>(Comparer<string>.Create(CompareEcosystems));
  foreach (var (ecosystem, dirs) in found) result[ecosystem] = dirs.ToList();
  return result;

  static string Dir(string path) => path.Contains('/') ? "/" + path[..path.LastIndexOf('/')] : "/";
  static bool IsUnder(string child, string parent) =>
    parent == "/" ? child != "/" : child.StartsWith(parent + "/", StringComparison.Ordinal);
}

// github-actions last, the rest alphabetical, so the file reads the same on every run.
static int CompareEcosystems(string a, string b) =>
  (a == "github-actions", b == "github-actions") switch
  {
    (true, false) => 1,
    (false, true) => -1,
    _ => string.CompareOrdinal(a, b),
  };

// The caller workflow references a shared workflow by SHA, so Dependabot should keep it current.
static void EnsureActions(SortedDictionary<string, List<string>> ecosystems)
{
  if (!ecosystems.ContainsKey("github-actions")) ecosystems["github-actions"] = ["/"];
}

static string RenderDependabot(IDictionary<string, List<string>> ecosystems, string level)
{
  var sb = new StringBuilder();
  sb.Append("# Dependabot opens dependency update pull requests.\n");
  sb.Append(level == "patch"
    ? "# Patch updates arrive grouped, one PR per ecosystem. Minor and major updates each get their own\n# PR, and their own issue under the dependency policy.\n"
    : "# Patch and minor updates arrive grouped, one PR per ecosystem. Each major update gets its own PR,\n# and its own issue under the dependency policy.\n");
  sb.Append("version: 2\nupdates:\n");
  foreach (var (ecosystem, dirs) in ecosystems)
  {
    sb.Append($"  - package-ecosystem: \"{ecosystem}\"\n");
    if (dirs.Count == 1) sb.Append($"    directory: {Quote(dirs[0])}\n");
    else
    {
      sb.Append("    directories:\n");
      foreach (var d in dirs) sb.Append($"      - {Quote(d)}\n");
    }
    sb.Append("    schedule:\n      interval: \"weekly\"\n");
    var group = (ecosystem == "github-actions" ? "actions" : ecosystem) + (level == "patch" ? "-patch" : "-minor-and-patch");
    sb.Append($"    groups:\n      {group}:\n");
    sb.Append(level == "patch" ? "        update-types: [\"patch\"]\n" : "        update-types: [\"minor\", \"patch\"]\n");
  }
  return sb.ToString();
}

// A YAML double-quoted scalar: backslashes and quotes escaped, control characters dropped.
static string Quote(string value) =>
  "\"" + new string(value.Where(c => !char.IsControl(c)).ToArray()).Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

// A workflow that already turns on auto-merge or merges dependency PRs. Reading Dependabot's
// metadata alone (for example to label PRs) doesn't count.
static bool IsAutoMergeWorkflow(string text) =>
  Regex.IsMatch(text,
    @"dependabot-automerge\.yml|gh\s+pr\s+merge\b[^\n]*--auto\b|enable-pull-request-automerge|enablePullRequestAutoMerge|merge-dependabot|dependabot-auto-merge|automerge-action",
    RegexOptions.IgnoreCase);

static string RenderCaller(string level, string pinRef, string version)
{
  var routine = level == "patch" ? "patch" : "patch and minor";
  return $$"""
    # Turns on auto-merge for routine Dependabot PRs ({{routine}} updates), so they merge once the
    # default branch's required status checks pass. Bigger updates are left for a person.
    # Shared workflow: https://github.com/{{SharedRepo}}#dependabot-auto-merge
    name: Dependabot Auto-Merge

    on:
      pull_request:
        types: [opened, synchronize, reopened]

    permissions:
      contents: write
      pull-requests: write

    jobs:
      automerge:
        if: github.event.pull_request.user.login == 'dependabot[bot]'
        uses: {{SharedRepo}}/{{SharedPath}}@{{pinRef}} # {{version}}
        with:
          max-update-type: {{level}}
          # Comma-separated dependency names never to auto-merge, for example "Newtonsoft.Json,react".
          # exclude-dependencies: ""

    """.Replace("\r\n", "\n");
}

// ---- Helpers ---------------------------------------------------------------------------------

string? Gh(params string[] arguments) => Run("gh", arguments);
string? Git(params string[] arguments) => Run("git", arguments);

string? Run(string file, string[] arguments)
{
  var info = new ProcessStartInfo(file)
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
      lastError = $"{file} timed out after 90 seconds";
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

static IEnumerable<string> Lines(string text) =>
  text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

static string FirstLine(string text) => Lines(text).FirstOrDefault() ?? "no details";

// ---- Self-test -------------------------------------------------------------------------------

static int SelfTest()
{
  var failures = 0;
  void Check(string name, bool ok, string detail = "")
  {
    if (ok) return;
    failures++;
    Console.Error.WriteLine($"FAIL {name}{(detail.Length > 0 ? ": " + detail : "")}");
  }
  string Show(SortedDictionary<string, List<string>> e) => string.Join("; ", e.Select(kv => $"{kv.Key}=[{string.Join(",", kv.Value)}]"));

  var dotnet = DetectEcosystems([
    "App.sln", "src/App/App.csproj", "tests/App.Tests/App.Tests.csproj", "global.json",
    ".github/workflows/ci.yml", "src/App/bin/Debug/packages.config", "docs/README.md",
  ]);
  Check("solution collapses projects", Show(dotnet) == "dotnet-sdk=[/]; nuget=[/]; github-actions=[/]", Show(dotnet));

  var projectsOnly = DetectEcosystems(["src/A/A.csproj", "src/B/B.fsproj"]);
  Check("projects without a solution", Show(projectsOnly) == "nuget=[/src/A,/src/B]", Show(projectsOnly));

  var mixed = DetectEcosystems([
    "package.json", "web/package.json", "web/package-lock.json", "web/node_modules/left-pad/package.json",
    "api/requirements-dev.txt", "tools/pyproject.toml", "tools/uv.lock",
    "Dockerfile", "deploy/api.Dockerfile", "infra/main.tf", "go.mod",
  ]);
  Check("mixed ecosystems",
    Show(mixed) == "docker=[/,/deploy]; gomod=[/]; npm=[/,/web]; pip=[/api]; terraform=[/infra]; uv=[/tools]",
    Show(mixed));

  var nested = DetectEcosystems([
    "Directory.Packages.props", "src/App.sln", "src/App/App.csproj", "samples/Demo/Demo.csproj",
  ]);
  Check("outermost nuget anchor covers nested ones", Show(nested) == "nuget=[/]", Show(nested));

  var stray = DetectEcosystems(["src/App.sln", "src/App/App.csproj", "samples/Demo/Demo.csproj"]);
  Check("project outside every solution kept", Show(stray) == "nuget=[/samples/Demo,/src]", Show(stray));

  var workspaces = DetectEcosystems([
    "package.json", "package-lock.json", "packages/a/package.json", "packages/b/package.json",
    "tools/site/package.json", "tools/site/yarn.lock",
    "pom.xml", "core/pom.xml", "Cargo.toml", "Cargo.lock", "crates/x/Cargo.toml",
  ]);
  Check("workspace members collapse, separate projects stay",
    Show(workspaces) == "cargo=[/]; maven=[/]; npm=[/,/tools/site]", Show(workspaces));

  Check("quote escapes", Quote("/a\"b\\c") == "\"/a\\\"b\\\\c\"", Quote("/a\"b\\c"));
  Check("auto-merge: gh flag after URL", IsAutoMergeWorkflow("run: gh pr merge \"$PR_URL\" --auto --squash"));
  Check("auto-merge: third-party action", IsAutoMergeWorkflow("uses: fastify/github-action-merge-dependabot@v3"));
  Check("auto-merge: metadata alone isn't", !IsAutoMergeWorkflow("uses: dependabot/fetch-metadata@v2\nrun: gh pr edit --add-label deps"));

  var withActions = DetectEcosystems(["App.slnx"]);
  EnsureActions(withActions);
  Check("actions added and last", Show(withActions) == "nuget=[/]; github-actions=[/]", Show(withActions));

  var minor = RenderDependabot(withActions, "minor");
  Check("minor groups minor and patch", minor.Contains("nuget-minor-and-patch:\n        update-types: [\"minor\", \"patch\"]"), minor);
  Check("actions group name", minor.Contains("actions-minor-and-patch:"), minor);
  var patch = RenderDependabot(withActions, "patch");
  Check("patch groups patch only", patch.Contains("nuget-patch:\n        update-types: [\"patch\"]") && !patch.Contains("\"minor\""), patch);
  var multi = RenderDependabot(new SortedDictionary<string, List<string>> { ["npm"] = ["/", "/web"] }, "minor");
  Check("several directories", multi.Contains("    directories:\n      - \"/\"\n      - \"/web\"\n") && !multi.Contains("directory:"), multi);

  var caller = RenderCaller("patch", "abc123", "v1.1.0");
  Check("caller pin and level",
    caller.Contains($"uses: {SharedRepo}/{SharedPath}@abc123 # v1.1.0\n") && caller.Contains("max-update-type: patch\n") && !caller.Contains("pull_request_target"),
    caller);

  // The example files in references/ are what this script renders, so they can't drift.
  var dir = AppContext.GetData("EntryPointFileDirectoryPath") as string;
  if (dir is null) Console.Error.WriteLine("skip: example comparison (script directory unknown)");
  else
  {
    var examples = Path.Combine(dir, "..", "references");
    var exampleEcosystems = new SortedDictionary<string, List<string>>(Comparer<string>.Create(CompareEcosystems))
    {
      ["nuget"] = ["/"],
      ["npm"] = ["/src/web"],
      ["github-actions"] = ["/"],
    };
    var dependabotExample = Path.Combine(examples, "dependabot.example.yml");
    var callerExample = Path.Combine(examples, "dependabot-automerge.example.yml");
    Check("dependabot.example.yml matches the renderer",
      File.Exists(dependabotExample) && File.ReadAllText(dependabotExample).Replace("\r\n", "\n") == RenderDependabot(exampleEcosystems, "minor"),
      dependabotExample);
    Check("dependabot-automerge.example.yml matches the renderer",
      File.Exists(callerExample) && File.ReadAllText(callerExample).Replace("\r\n", "\n") == RenderCaller("minor", "<commit SHA>", "<release tag>"),
      callerExample);
  }

  Console.WriteLine(failures == 0 ? "self-test: all checks passed" : $"self-test: {failures} failed");
  return failures == 0 ? 0 : 1;
}
