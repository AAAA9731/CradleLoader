#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace CradleLoader.AI.Authoring;

/// <summary>
/// .cai 文档校验的入口。实现按关注点分到同一个 partial 类的多个文件里：本文件是入口与文档级 schema，
/// <c>CaiValidator.Trees.cs</c> 管树表与节点图的完整性，<c>CaiValidator.SubTrees.cs</c> 管 SubTree 对别的行为的引用，
/// <c>CaiValidator.Parameters.cs</c> 管行为参数与端口取值的类型一致性，<c>CaiValidator.Editor.cs</c> 管编辑器元数据。
/// </summary>
public static partial class CaiValidator
{
    public const int MaxTrees = 256;
    public const int MaxNodes = 10000;

    /// <summary>校验一份 .cai 文档，返回全部诊断（错误和警告）；有没有错误用 <see cref="HasErrors"/> 判断。</summary>
    /// <param name="document">要校验的文档；为 <c>null</c> 时返回一条 CAI0001 错误。</param>
    /// <param name="catalog">节点目录；为 <c>null</c> 时不检查节点类型是否认识。</param>
    /// <param name="resolveBehavior">按行为 id 找别的行为文档（编辑器用项目里的 .cai 和内置行为）。给了才检查被引用的行为在不在、会不会绕回本行为；
    /// 为 null 时只检查 SubTree 不引用自身，跨行为的检查在全部加载后做（<c>BehaviorRepository.CheckReferences</c>）。</param>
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

    /// <summary>文档头部与规模上限：格式名、版本、必填 id/mainTree、导入与树的数量。</summary>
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
