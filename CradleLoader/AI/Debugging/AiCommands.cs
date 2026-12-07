#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CradleLoader.DevConsole;

namespace CradleLoader.AI;

/// <summary>Console command <c>ai</c>: after editing a .cai, <c>ai reload</c> rereads the trees folder (or one file in it) without restarting the game.</summary>
internal static class AiCommands
{
    [CLCommand("ai", Description = "AI behavior trees. 'ai reload' re-reads the .cai files in the trees folder (or just one, by file name); SubTrees that use it update too.", Usage = "reload [file]")]
    private static string Ai(string? action = null, string? file = null)
    {
        if (action == null)
        {
            throw new ConsoleUsageException("Say what to do.");
        }

        if (!string.Equals(action, "reload", StringComparison.OrdinalIgnoreCase))
        {
            throw new ConsoleUsageException("Unknown action '" + action + "'.");
        }

        string treesDir = AIModule.TreesDirectory;
        return file == null ? ReloadAll(treesDir) : ReloadOne(treesDir, file);
    }

    static string ReloadAll(string treesDir)
    {
        List<string> paths = FindFiles(treesDir);
        return paths.Count == 0 ? "No .cai files in " + treesDir + "." : Reload(treesDir, paths);
    }

    static string ReloadOne(string treesDir, string file)
    {
        if (Path.IsPathRooted(file))
        {
            throw new ConsoleUsageException("Give a file name, or a path relative to " + treesDir + ".");
        }

        List<string> all = FindFiles(treesDir);
        string wanted = Path.GetFullPath(Path.Combine(treesDir, file));
        List<string> matches = all.Where(p => string.Equals(Path.GetFullPath(p), wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 0)
        {
            // Without a relative path, look up by file name; add .cai if the extension is missing.
            string name = file.EndsWith(".cai", StringComparison.OrdinalIgnoreCase) ? file : file + ".cai";
            matches = all.Where(p => string.Equals(Path.GetFileName(p), name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count > 1)
            {
                throw new ConsoleUsageException("'" + file + "' is in more than one folder: "
                    + string.Join(", ", matches.Select(p => Path.GetRelativePath(treesDir, p))) + ". Give the path relative to the trees folder.");
            }
        }

        if (matches.Count == 0)
        {
            throw new ConsoleUsageException("No .cai file named '" + file + "' in " + treesDir + ".");
        }

        return Reload(treesDir, matches);
    }

    static string Reload(string treesDir, List<string> paths)
    {
        int ok = 0;
        var failed = new List<string>();
        foreach (string path in paths)
        {
            string? error = BehaviorRepository.LoadFile(path);
            if (error == null)
            {
                ok++;
                continue;
            }

            failed.Add(Path.GetRelativePath(treesDir, path) + ": " + error.Replace("\n", "\n    "));
        }

        var text = new StringBuilder();
        text.Append("Reloaded ").Append(ok).Append(ok == 1 ? " .cai file." : " .cai files.");
        if (failed.Count > 0)
        {
            text.Append("\nFailed ").Append(failed.Count).Append(" (the previous version stays in use):");
            foreach (string line in failed)
            {
                text.Append("\n  ").Append(line);
            }
        }

        return text.ToString();
    }

    static List<string> FindFiles(string treesDir)
        => Directory.Exists(treesDir)
            ? Directory.EnumerateFiles(treesDir, "*.cai", SearchOption.AllDirectories).ToList()
            : new List<string>();
}
