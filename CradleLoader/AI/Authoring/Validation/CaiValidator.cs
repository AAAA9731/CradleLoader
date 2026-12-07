#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace CradleLoader.AI.Authoring;

/// <summary>
/// Entry point of .cai document validation. The implementation is split by concern across files of one partial class: this file is the entry point and document-level schema,
/// <c>CaiValidator.Trees.cs</c> covers tree table and node graph integrity, <c>CaiValidator.SubTrees.cs</c> covers SubTree references to other behaviors,
/// <c>CaiValidator.Parameters.cs</c> covers type consistency of behavior parameters and port values, and <c>CaiValidator.Editor.cs</c> covers editor metadata.
/// </summary>
public static partial class CaiValidator
{
    public const int MaxTrees = 256;
    public const int MaxNodes = 10000;

    /// <summary>Validates a .cai document and returns all diagnostics (errors and warnings); use <see cref="HasErrors"/> to tell whether there are errors.</summary>
    /// <param name="document">Document to validate; <c>null</c> gives one CAI0001 error.</param>
    /// <param name="catalog">Node catalog; with <c>null</c> node types are not checked.</param>
    /// <param name="resolveBehavior">Finds another behavior document by behavior id (the editor uses the project's .cai files and built-in behaviors). Only when given are referenced behaviors checked for existence and for looping back to this behavior;
    /// with null only self-reference of SubTree is checked, and cross-behavior checks run after everything is loaded (<c>BehaviorRepository.CheckReferences</c>).</param>
    public static IReadOnlyList<CaiDiagnostic> Validate(CaiDocument? document, CaiNodeCatalog? catalog = null,
        Func<string, CaiDocument?>? resolveBehavior = null)
    {
        var result = new List<CaiDiagnostic>();
        if (document == null)
        {
            result.Add(Error("CAI0001", "The .cai document is null."));
            return result;
        }

        ValidateSchema(document, result);
        Dictionary<string, CaiTree> trees = ValidateTrees(document, catalog, result);
        ValidateSubTrees(document, trees, resolveBehavior, result);
        ValidateParameters(document.BehaviorParameters, result);
        ValidateEditor(document, result);
        return result;
    }

    public static bool HasErrors(IEnumerable<CaiDiagnostic> diagnostics)
        => diagnostics.Any(x => x.Severity == CaiDiagnosticSeverity.Error);

    /// <summary>Document header and size limits: format name, version, required id/mainTree, number of imports and trees.</summary>
    static void ValidateSchema(CaiDocument document, List<CaiDiagnostic> result)
    {
        if (!string.Equals(document.Format, CaiDocument.FormatName, StringComparison.Ordinal))
            result.Add(Error("CAI0002", $"format must be '{CaiDocument.FormatName}'."));
        if (document.Version != CaiDocument.CurrentVersion)
            result.Add(Error("CAI0003", $"Unsupported .cai version {document.Version}."));
        if (string.IsNullOrWhiteSpace(document.Id)) result.Add(Error("CAI0004", "Behavior id is required."));
        if (string.IsNullOrWhiteSpace(document.MainTree)) result.Add(Error("CAI0005", "mainTree is required."));
        if (document.Imports.Count > 0)
            result.Add(Error("CAI0006", "imports are no longer supported. Use a SubTree node with the other behavior's id."));
        if (document.Trees.Count > MaxTrees) result.Add(Error("CAI0007", $"At most {MaxTrees} trees are allowed."));
    }

    static CaiDiagnostic Error(string code, string message, string? tree = null, string? node = null)
        => new CaiDiagnostic(code, CaiDiagnosticSeverity.Error, message, tree, node);

    static CaiDiagnostic Warning(string code, string message, string? tree = null, string? node = null)
        => new CaiDiagnostic(code, CaiDiagnosticSeverity.Warning, message, tree, node);
}
