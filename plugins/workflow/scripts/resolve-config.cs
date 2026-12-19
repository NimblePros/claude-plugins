#!/usr/bin/env dotnet
// Resolves workflow-plugin configuration for whichever repo Claude Code is
// working in. Run with:
//
//   dotnet ./resolve-config.cs
//
// Precedence, highest first, per key:
//   1. Environment variable  (NIMBLEPROS_PLANS_DIR, NIMBLEPROS_SPECS_DIR,
//                             NIMBLEPROS_VERIFY_COMMAND, NIMBLEPROS_PRIORITY_CONVENTION,
//                             NIMBLEPROS_ROADMAP_PATH, NIMBLEPROS_TRIAGE_AUTO_APPLY)
//   2. <repo-root>/.tools/nimblepros/config.json   (https://tools-dir.github.io/spec/)
//   3. <repo-root>/.claude/nimblepros.json         (legacy location, still supported)
//   4. Built-in default
//
// The two files are merged key by key, so a repo can move keys to the .tools
// location one at a time. Prints one KEY=value line per setting on stdout and
// nothing else. An empty value means "not set". Always exits 0: a missing or
// malformed config falls back to defaults (with a note on stderr) so the
// workflow never stalls.

using System.Text.Json;

var defaults = new Dictionary<string, string>
{
  ["plansDir"] = ".claude/plans",
  ["specsDir"] = ".claude/specs",
  ["verifyCommand"] = "dotnet build && dotnet test && dotnet format --verify-no-changes",
  ["priorityConvention"] = "",
  ["roadmapPath"] = "",
  ["triageAutoApply"] = "false",
};

static string EnvNameFor(string key) =>
  "NIMBLEPROS_" + string.Concat(key.Select(c => char.IsUpper(c) ? "_" + c : $"{c}")).ToUpperInvariant();

static string FindRepoRoot()
{
  var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
  while (dir is not null)
  {
    // `.git` is a directory in a normal clone and a file in a worktree or submodule.
    var git = Path.Combine(dir.FullName, ".git");
    if (Directory.Exists(git) || File.Exists(git)) return dir.FullName;
    dir = dir.Parent;
  }
  return Directory.GetCurrentDirectory();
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
        _ => null,
      };

      if (!string.IsNullOrWhiteSpace(text)) values[key] = text;
    }
  }
  catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
  {
    Console.Error.WriteLine($"note: could not read {path} ({ex.Message}); ignoring it.");
  }

  return values;
}

var root = FindRepoRoot();
var toolsConfig = ReadConfig(Path.Combine(root, ".tools", "nimblepros", "config.json"));
var legacyConfig = ReadConfig(Path.Combine(root, ".claude", "nimblepros.json"));

foreach (var (key, fallback) in defaults)
{
  var value = Environment.GetEnvironmentVariable(EnvNameFor(key)) is { Length: > 0 } fromEnv ? fromEnv.Trim()
            : toolsConfig.TryGetValue(key, out var toolsValue) ? toolsValue
            : legacyConfig.TryGetValue(key, out var legacyValue) ? legacyValue
            : fallback;

  Console.WriteLine($"{key}={value.ReplaceLineEndings(" ")}");
}

return 0;
