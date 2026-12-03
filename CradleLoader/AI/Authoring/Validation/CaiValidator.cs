#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace CradleLoader.AI.Authoring;

/// <summary>
/// .cai 文档校验的入口。实现按关注点分到同一个 partial 类的多个文件里：本文件是入口与文档级 schema，
/// <c>CaiValidator.Trees.cs</c> 管树表与节点图的完整性，<c>CaiValidator.SubTrees.cs</c> 管树间引用递归，
/// <c>CaiValidator.Attributes.cs</c> 管行为属性与端口取值的类型一致性，<c>CaiValidator.Editor.cs</c> 管编辑器元数据。
/// </summary>
public static partial class CaiValidator
{
    public const int MaxTrees = 256;
    public const int MaxNodes = 10000;
    public const int MaxImports = 64;

    public static IReadOnlyList<CaiDiagnostic> Validate(CaiDocument? document, CaiNodeCatalog? catalog = null)
    {
        var result = new List<CaiDiagnostic>();
        if (document == null)
        {
            result.Add(Error("CAI0001", "The .cai document is null."));
            return result;
        }

        ValidateSchema(document, result);
        Dictionary<string, CaiTree> trees = ValidateTrees(document, catalog, result);
        ValidateSubTrees(trees, result);
        ValidateAttributes(document.BehaviorAttributes, result);
        ValidateEditor(document, result);
        return result;
    }

    public static bool HasErrors(IEnumerable<CaiDiagnostic> diagnostics)
        => diagnostics.Any(x => x.Severity == CaiDiagnosticSeverity.Error);

    /// <summary>文档头部与规模上限：格式名、版本、必填 id/mainTree、导入与树的数量。</summary>
    static void ValidateSchema(CaiDocument document, List<CaiDiagnostic> result)
    {
        if (!string.Equals(document.Format, CaiDocument.FormatName, StringComparison.Ordinal))
            result.Add(Error("CAI0002", $"format must be '{CaiDocument.FormatName}'."));
        if (document.Version != CaiDocument.CurrentVersion)
            result.Add(Error("CAI0003", $"Unsupported .cai version {document.Version}."));
        if (string.IsNullOrWhiteSpace(document.Id)) result.Add(Error("CAI0004", "Behavior id is required."));
        if (string.IsNullOrWhiteSpace(document.MainTree)) result.Add(Error("CAI0005", "mainTree is required."));
        if (document.Imports.Count > MaxImports) result.Add(Error("CAI0006", $"At most {MaxImports} imports are allowed."));
        if (document.Trees.Count > MaxTrees) result.Add(Error("CAI0007", $"At most {MaxTrees} trees are allowed."));
    }

    static CaiDiagnostic Error(string code, string message, string? tree = null, string? node = null)
        => new CaiDiagnostic(code, CaiDiagnosticSeverity.Error, message, tree, node);
}
