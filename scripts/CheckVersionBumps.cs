#!/usr/bin/env dotnet
// Fails when a plugin changed without a version bump.
//
//     dotnet run scripts/CheckVersionBumps.cs [--base <ref>] [--head <ref>]
//
// Claude Code offers an update to installed copies of a plugin only when the `version` in its
// .claude-plugin/plugin.json changes: a change that ships without a bump never reaches anyone who
// already has the plugin. This compares <head> (default HEAD) with its merge base with <base>
// (default origin/main) and, for every plugins/<name>/ with changed files, requires the version at
// <head> to be greater than the version at the merge base.
//
// Exempt: a plugin's top-level README.md (documentation only, not loaded by Claude Code), plugins
// that are new (no manifest at the merge base), and plugins that were removed.

using System.Diagnostics;
using System.Text.Json;

var baseRef = "origin/main";
var headRef = "HEAD";
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--base" when i + 1 < args.Length: baseRef = args[++i]; break;
        case "--head" when i + 1 < args.Length: headRef = args[++i]; break;
        default:
            Console.Error.WriteLine($"Unknown argument: {args[i]}");
            Console.Error.WriteLine("Usage: dotnet run scripts/CheckVersionBumps.cs [--base <ref>] [--head <ref>]");
            return 2;
    }
}

if (Git("merge-base", baseRef, headRef) is not { } mergeBase)
{
    Console.Error.WriteLine($"Could not find a merge base of {baseRef} and {headRef}. "
                          + "In CI, check out with fetch-depth: 0.");
    return 2;
}
mergeBase = mergeBase.Trim();

var changed = (Git("diff", "--name-only", mergeBase, headRef) ?? "")
    .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

// plugins/<name>/<rest> → name, ignoring the plugin's README.md.
var touched = changed
    .Select(path => path.Split('/'))
    .Where(parts => parts.Length >= 3 && parts[0] == "plugins")
    .Where(parts => !(parts.Length == 3 && parts[2].Equals("README.md", StringComparison.OrdinalIgnoreCase)))
    .Select(parts => parts[1])
    .Distinct()
    .Order()
    .ToList();

List<string> errors = [];
foreach (var plugin in touched)
{
    var manifest = $"plugins/{plugin}/.claude-plugin/plugin.json";
    var before = VersionAt(mergeBase, manifest);
    var after = VersionAt(headRef, manifest);

    if (after.Missing)
    {
        Console.WriteLine($"  {plugin}: removed, skipped");
        continue;
    }
    if (before.Missing)
    {
        Console.WriteLine($"  {plugin}: new plugin ({after.Version ?? "no version"}), skipped");
        continue;
    }
    if (after.Version is null)
    {
        errors.Add($"{plugin}: {manifest} has no `version`");
        continue;
    }
    if (before.Version is not null && Compare(after.Version, before.Version) <= 0)
    {
        errors.Add($"{plugin}: files changed but version is {after.Version} (was {before.Version}). "
                 + $"Bump `version` in {manifest}: patch for fixes, minor for new skills/commands/agents, "
                 + "major for removals or renames.");
        continue;
    }
    Console.WriteLine($"  {plugin}: {before.Version ?? "none"} -> {after.Version}");
}

if (touched.Count == 0)
{
    Console.WriteLine("No plugin files changed.");
}

if (errors.Count > 0)
{
    Console.Error.WriteLine($"Version bump check failed ({errors.Count}):");
    foreach (var e in errors)
    {
        Console.Error.WriteLine($"  - {e}");
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
        {
            Console.WriteLine($"::error::{e}");
        }
    }
    return 1;
}

Console.WriteLine("Version bump check passed.");
return 0;

(bool Missing, string? Version) VersionAt(string rev, string path)
{
    if (Git("show", $"{rev}:{path}") is not { } json)
    {
        return (true, null);
    }
    try
    {
        using var doc = JsonDocument.Parse(json);
        return (false, doc.RootElement.TryGetProperty("version", out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null);
    }
    catch (JsonException)
    {
        return (false, null);
    }
}

// Semantic-version precedence: numeric major.minor.patch, then a release outranks a prerelease.
static int Compare(string a, string b)
{
    static (int[] Core, string Pre) Parse(string v)
    {
        var core = v.Split('+')[0];
        var dash = core.IndexOf('-');
        var pre = dash >= 0 ? core[(dash + 1)..] : "";
        var nums = (dash >= 0 ? core[..dash] : core).Split('.')
            .Select(p => int.TryParse(p, out var n) ? n : 0)
            .Concat(Enumerable.Repeat(0, 3))
            .Take(3)
            .ToArray();
        return (nums, pre);
    }

    var (ca, pa) = Parse(a);
    var (cb, pb) = Parse(b);
    for (var i = 0; i < 3; i++)
    {
        if (ca[i] != cb[i]) return ca[i].CompareTo(cb[i]);
    }
    if (pa == pb) return 0;
    if (pa == "") return 1;
    if (pb == "") return -1;
    return string.CompareOrdinal(pa, pb);
}

static string? Git(params string[] arguments)
{
    var psi = new ProcessStartInfo("git")
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
    };
    foreach (var a in arguments) psi.ArgumentList.Add(a);
    using var process = Process.Start(psi)!;
    var output = process.StandardOutput.ReadToEnd();
    process.StandardError.ReadToEnd();
    process.WaitForExit();
    return process.ExitCode == 0 ? output : null;
}
