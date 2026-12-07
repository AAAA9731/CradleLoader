using System.Text;
using CradleLoader.Map.Authoring;

namespace AicTmapToCmap;

internal static class Program
{
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (!CliOptions.TryParse(args, out CliOptions options, out string? error))
        {
            Console.Error.WriteLine(error); PrintHelp(); return 2;
        }
        if (options.ShowHelp) { PrintHelp(); return 0; }

        string input = Path.GetFullPath(options.InputPath!);
        if (!File.Exists(input) && !Directory.Exists(input))
        {
            Console.Error.WriteLine("Input does not exist: " + input); return 2;
        }
        string? gameRoot = WorkspaceDefaults.ResolveGameRoot(options.GameRoot);
        string? chips = options.ChipsPath;
        if (string.IsNullOrWhiteSpace(chips) && gameRoot != null)
            chips = Path.Combine(gameRoot, "AliceInCradle_Data", "StreamingAssets", "m2d", "__m2d_chips.dat");
        if (string.IsNullOrWhiteSpace(chips) || !File.Exists(chips))
        {
            Console.Error.WriteLine("Cannot find __m2d_chips.dat; check aic_path.txt in the CradleLoader repository root, or use --game-root / --chips.");
            return 2;
        }

        IReadOnlyList<string> files = ResolveInputs(input, options.Recursive);
        if (files.Count == 0)
        {
            Console.Error.WriteLine("No .tmap files found. For a folder input, add --recursive to search subfolders."); return 2;
        }
        if (files.Count > 1 && options.MapKey != null)
        {
            Console.Error.WriteLine("--key can only be used when converting a single file."); return 2;
        }

        ChipCatalog catalog;
        try
        {
            catalog = ChipCatalog.Load(Path.GetFullPath(chips));
            Console.WriteLine($"Loaded chip catalog: {catalog.Count} concrete images");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"{chips}: error TMAP9001: {ex.GetType().Name}: {ex.Message}"); return 1;
        }

        int failed = 0;
        int warnings = 0;
        foreach (string file in files)
        {
            var diagnostics = new DiagnosticSink();
            try
            {
                string output = ResolveOutput(input, file, options.OutputPath);
                if (File.Exists(output) && !options.Force)
                {
                    diagnostics.Error("TMAP1001", output, -1, "Output already exists; use --force to overwrite");
                }
                else
                {
                    CmapDocument document = new TmapConverter(file, catalog, diagnostics).Convert();
                    if (!string.IsNullOrWhiteSpace(options.MapKey)) document.Key = options.MapKey;
                    string xml = document.ToXml(); // uses the official CradleLoader.Map CMAP validator
                    if (!diagnostics.HasErrors)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                        File.WriteAllText(output, xml, new UTF8Encoding(false));
                        Console.WriteLine($"Converted: {file} -> {output}");
                    }
                }
            }
            catch (Exception ex)
            {
                diagnostics.Error("TMAP9999", file, -1, $"{ex.GetType().Name}: {ex.Message}");
            }
            PrintDiagnostics(diagnostics.Items);
            if (diagnostics.HasErrors) failed++;
            if (diagnostics.HasWarnings) warnings++;
        }
        Console.WriteLine($"Done: {files.Count - failed}/{files.Count} converted, {failed} failed.");
        if (failed > 0) return 1;
        return options.Strict && warnings > 0 ? 3 : 0;
    }

    private static IReadOnlyList<string> ResolveInputs(string input, bool recursive)
    {
        if (File.Exists(input)) return new[] { input };
        return Directory.EnumerateFiles(input, "*.tmap", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
            .Where(x => !x.EndsWith(".old.tmap", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static string ResolveOutput(string inputRoot, string inputFile, string? outputOption)
    {
        if (File.Exists(inputRoot))
        {
            if (string.IsNullOrWhiteSpace(outputOption)) return Path.ChangeExtension(inputFile, ".cmap");
            string output = Path.GetFullPath(outputOption);
            return Directory.Exists(output) ? Path.Combine(output, Path.GetFileNameWithoutExtension(inputFile) + ".cmap") : output;
        }
        string root = string.IsNullOrWhiteSpace(outputOption) ? Path.Combine(inputRoot, "cmap-out") : Path.GetFullPath(outputOption);
        string relative = Path.GetRelativePath(inputRoot, inputFile);
        return Path.Combine(root, Path.ChangeExtension(relative, ".cmap"));
    }

    private static void PrintDiagnostics(IEnumerable<ConversionDiagnostic> diagnostics)
    {
        foreach (ConversionDiagnostic diagnostic in diagnostics)
        {
            TextWriter writer = diagnostic.Severity == DiagnosticSeverity.Info ? Console.Out : Console.Error;
            writer.WriteLine(diagnostic);
        }
    }

    private static void PrintHelp() => Console.WriteLine("""
AicTmapToCmap - converter from AliceInCradle vanilla TMAP v4 to CradleLoader.Map CMAP

Usage:
  AicTmapToCmap <file.tmap> [-o file.cmap] [--key new_map_key] [--force]
  AicTmapToCmap <directory> [-o output-directory] [--recursive] [--force]

Options:
  -o, --output <path>   output file or folder
  -r, --recursive       scan folders recursively
  -f, --force           allow overwriting existing CMAP (the input TMAP is never modified)
  --game-root <path>    AliceInCradle game root folder
  --chips <path>        explicit path to __m2d_chips.dat
  --key <map-key>       use a new key when converting a single file (to avoid the ownership protection of vanilla keys)
  --strict              return exit code 3 on any conversion warning
  -h, --help            show help

By default, looks upward from the current folder (or this program's folder) for the CradleLoader repository and reads aic_path.txt in its root to locate the game. The converter only reads TMAP and chip catalog metadata;
CMAP only records PixelLiner source paths and map data; vanilla image assets are not copied, exported or packed.
""");
}
