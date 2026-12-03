#nullable enable
namespace CradleLoader.AI.Authoring;

public enum CaiDiagnosticSeverity
{
    Warning,
    Error,
}

public sealed class CaiDiagnostic
{
    public CaiDiagnostic(string code, CaiDiagnosticSeverity severity, string message,
        string? treeId = null, string? nodeId = null)
    {
        Code = code;
        Severity = severity;
        Message = message;
        TreeId = treeId;
        NodeId = nodeId;
    }

    public string Code { get; }
    public CaiDiagnosticSeverity Severity { get; }
    public string Message { get; }
    public string? TreeId { get; }
    public string? NodeId { get; }
    public override string ToString() => $"{Code}: {Message}";
}
