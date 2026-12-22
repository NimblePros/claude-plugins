#!/usr/bin/env dotnet
// Resolves workflow-plugin configuration for whichever repo Claude Code is
// working in. Run with:
//
//   dotnet ./resolve-config.cs
//
// Precedence, highest first, per key:
//   1. Environment variable  (NIMBLEPROS_PLANS_DIR, NIMBLEPROS_SPECS_DIR,
//                             NIMBLEPROS_VERIFY_COMMAND, NIMBLEPROS_PRIORITY_CONVENTION,
//                             NIMBLEPROS_ROADMAP_PATH, NIMBLEPROS_TRIAGE_AUTO_APPLY,
//                             NIMBLEPROS_DEPENDENCY_AUTO_UPDATE_LEVEL,
//                             NIMBLEPROS_DEPENDENCY_STALE_PR_DAYS)
//   2. <repo-root>/.tools/nimblepros/config.json   (https://tools-dir.github.io/spec/)
//   3. <repo-root>/.claude/nimblepros.json         (legacy location, still supported)
//   4. Built-in default
//
// The two files are merged key by key, so a repo can move keys to the .tools
// location one at a time. <repo-root> is the nearest directory with a `.git`
// directory or file that holds either config file; if none does, the nearest one.
// That way a worktree uses its own config when it has one, and otherwise the
// config of the repository it belongs to.
//
// Prints one KEY=value line per setting on stdout and nothing else. An empty
// value means "not set". Boolean settings always print `true` or `false`; choice and
// whole-number settings print a valid value or their default.
// Always exits 0: a missing or malformed config falls back to defaults (with a
// note on stderr) so the workflow never stalls.

using System.Text.Json;

var defaults = new Dictionary<string, string>
{
  ["plansDir"] = ".claude/plans",
  ["specsDir"] = ".claude/specs",
  ["verifyCommand"] = "dotnet build && dotnet test && dotnet format --verify-no-changes",
  ["priorityConvention"] = "",
  ["roadmapPath"] = "",
  ["triageAutoApply"] = "false",
  ["dependencyAutoUpdateLevel"] = "minor",
  ["dependencyStalePrDays"] = "14",
};

var booleanKeys = new HashSet<string> { "triageAutoApply" };

// Keys that accept only these values, compared ignoring case.
var choiceKeys = new Dictionary<string, string[]>
{
  ["dependencyAutoUpdateLevel"] = ["patch", "minor"],
};

// Keys that accept only a whole number of at least 1.
var positiveIntegerKeys = new HashSet<string> { "dependencyStalePrDays" };

static string EnvNameFor(string key) =>
  "NIMBLEPROS_" + string.Concat(key.Select(c => char.IsUpper(c) ? "_" + c : $"{c}")).ToUpperInvariant();

static string ToolsConfigPath(string root) => Path.Combine(root, ".tools", "nimblepros", "config.json");
static string LegacyConfigPath(string root) => Path.Combine(root, ".claude", "nimblepros.json");

static string FindRepoRoot()
{
  string? nearest = null;
  var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
  while (dir is not null)
  {
    // `.git` is a directory in a normal clone and a file in a worktree or submodule.
    var git = Path.Combine(dir.FullName, ".git");
    if (Directory.Exists(git) || File.Exists(git))
    {
      nearest ??= dir.FullName;
      if (File.Exists(ToolsConfigPath(dir.FullName)) || File.Exists(LegacyConfigPath(dir.FullName)))
        return dir.FullName;
    }
    dir = dir.Parent;
  }
  return nearest ?? Directory.GetCurrentDirectory();
}

string? Normalize(string key, string? value, string source)
{
  if (string.IsNullOrWhiteSpace(value)) return null;
  value = value.Trim();

  if (choiceKeys.TryGetValue(key, out var choices))
  {
    var match = choices.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase));
    if (match is null)
      Console.Error.WriteLine($"note: {key}={value} from {source} is not one of {string.Join(", ", choices)}; ignoring it.");
    return match;
  }

  if (positiveIntegerKeys.Contains(key))
  {
    if (int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number) && number >= 1)
      return number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    Console.Error.WriteLine($"note: {key}={value} from {source} is not a whole number of at least 1; ignoring it.");
    return null;
  }

  if (!booleanKeys.Contains(key)) return value;

  switch (value.ToLowerInvariant())
  {
    case "true" or "1" or "yes" or "on": return "true";
    case "false" or "0" or "no" or "off": return "false";
    default:
      Console.Error.WriteLine($"note: {key}={value} from {source} is not a boolean; ignoring it.");
      return null;
  }
}

Dictionary<string, string> ReadConfig(string path)
{
  var values = new Dictionary<string, string>();
  if (!File.Exists(path)) return values;

  try
  {
    using var doc = JsonDocument.Parse(
      File.ReadAllText(path),
      new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

    if (doc.RootElement.ValueKind != JsonValueKind.Object) return values;

    foreach (var key in defaults.Keys)
    {
      if (!doc.RootElement.TryGetProperty(key, out var value)) continue;

      var text = value.ValueKind switch
      {
        JsonValueKind.String => value.GetString()?.Trim(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Number => value.GetRawText(),
        _ => null,
      };

      if (Normalize(key, text, path) is { } normalized) values[key] = normalized;
    }
  }
  catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
  {
    Console.Error.WriteLine($"note: could not read {path} ({ex.Message}); ignoring it.");
  }

  return values;
}

var root = FindRepoRoot();
var toolsConfig = ReadConfig(ToolsConfigPath(root));
var legacyConfig = ReadConfig(LegacyConfigPath(root));

foreach (var (key, fallback) in defaults)
{
  var envName = EnvNameFor(key);
  var value = Normalize(key, Environment.GetEnvironmentVariable(envName), envName) is { } fromEnv ? fromEnv
            : toolsConfig.TryGetValue(key, out var toolsValue) ? toolsValue
            : legacyConfig.TryGetValue(key, out var legacyValue) ? legacyValue
            : fallback;

  Console.WriteLine($"{key}={value.ReplaceLineEndings(" ")}");
}

return 0;
