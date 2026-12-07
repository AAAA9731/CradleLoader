#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace CradleLoader.AI.Authoring;

public static partial class CaiValidator
{
    /// <summary>
    /// Editor metadata only affects the canvas display, not the runtime, so everything here is only a Warning:
    /// a layout referencing a missing node or an invalid zoom value is just "ignored".
    /// </summary>
    static void ValidateEditor(CaiDocument document, List<CaiDiagnostic> result)
    {
        var known = new HashSet<string>(document.Trees.SelectMany(x => x.Nodes).Select(x => x.Id), StringComparer.Ordinal);
        foreach (KeyValuePair<string, CaiNodeLayout> layout in document.Editor.Nodes)
            if (!known.Contains(layout.Key))
                result.Add(new CaiDiagnostic("CAI0901", CaiDiagnosticSeverity.Warning,
                    $"Editor layout references unknown node '{layout.Key}'.", nodeId: layout.Key));

        double zoom = document.Editor.Viewport.Zoom;
        if (double.IsNaN(zoom) || double.IsInfinity(zoom) || zoom <= 0)
            result.Add(new CaiDiagnostic("CAI0902", CaiDiagnosticSeverity.Warning, "Editor zoom is invalid and will be ignored."));
    }
}
