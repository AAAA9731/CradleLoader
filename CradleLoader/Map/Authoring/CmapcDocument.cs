// Shared by the editor and the loader. Nullable annotations are off here; return values that may be null are noted in the summary.
#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace CradleLoader.Map.Authoring
{
    /// <summary>
    /// .cmapc: the transition connection graph between custom maps in a project, one per project. Shared by editor saving, the generator and the game.
    /// Each <see cref="CmapcLink"/> connects two markers (map key + marker key), two-way by default.
    /// Edge exits (<c>ExitL_/ExitT_/ExitR_/ExitB_</c>) can only connect to edge exits on the opposite side (right to left, bottom to top);
    /// doors (<c>ExitD_</c>) can connect to any marker; other markers can only be landing points, so they may only appear as the end of a one-way link.
    /// </summary>
    public sealed class CmapcDocument
    {
        public const int CurrentVersion = 1;
        public const string Extension = ".cmapc";

        public int Version { get; set; } = CurrentVersion;
        public List<CmapcLink> Links { get; } = new List<CmapcLink>();

        /// <summary>Positions of map nodes in the editor; not read by the game.</summary>
        public List<CmapcNodePosition> Positions { get; } = new List<CmapcNodePosition>();

        public static CmapcDocument Parse(string xml, string sourceName = Extension)
        {
            if (string.IsNullOrWhiteSpace(xml)) throw new CmapFormatException(sourceName + " is empty.");
            XDocument xdoc;
            try
            {
                xdoc = XDocument.Parse(xml);
            }
            catch (XmlException ex)
            {
                throw new CmapFormatException(sourceName + ": " + ex.Message, ex);
            }

            XElement root = xdoc.Root;
            if (root == null || root.Name.LocalName != "cmapc")
                throw new CmapFormatException(sourceName + ": the root element must be <cmapc>.");

            var document = new CmapcDocument();
            string version = (string)root.Attribute("version");
            if (version != null)
            {
                if (!int.TryParse(version, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                    throw new CmapFormatException(sourceName + ": invalid version '" + version + "'.");
                document.Version = v;
            }
            if (document.Version != CurrentVersion)
                throw new CmapFormatException(sourceName + ": unsupported .cmapc version " + document.Version + "; expected " + CurrentVersion + ".");

            foreach (XElement node in root.Elements())
            {
                switch (node.Name.LocalName)
                {
                    case "link":
                        document.Links.Add(new CmapcLink
                        {
                            Map = Attr(node, "map"),
                            Lp = Attr(node, "lp"),
                            ToMap = Attr(node, "toMap"),
                            ToLp = Attr(node, "toLp"),
                            OneWay = string.Equals(Attr(node, "oneWay"), "true", StringComparison.OrdinalIgnoreCase),
                        });
                        break;
                    case "editor":
                        foreach (XElement position in node.Elements().Where(x => x.Name.LocalName == "node"))
                        {
                            document.Positions.Add(new CmapcNodePosition
                            {
                                Map = Attr(position, "map"),
                                X = Number(position, "x"),
                                Y = Number(position, "y"),
                            });
                        }
                        break;
                }
            }
            return document;
        }

        public string ToXml()
        {
            var root = new XElement("cmapc", new XAttribute("version", Version));
            foreach (CmapcLink link in Links)
            {
                var element = new XElement("link",
                    new XAttribute("map", link.Map ?? ""),
                    new XAttribute("lp", link.Lp ?? ""),
                    new XAttribute("toMap", link.ToMap ?? ""),
                    new XAttribute("toLp", link.ToLp ?? ""));
                if (link.OneWay) element.Add(new XAttribute("oneWay", "true"));
                root.Add(element);
            }
            if (Positions.Count > 0)
            {
                root.Add(new XElement("editor", Positions.Select(p => new XElement("node",
                    new XAttribute("map", p.Map ?? ""),
                    new XAttribute("x", p.X.ToString("0.##", CultureInfo.InvariantCulture)),
                    new XAttribute("y", p.Y.ToString("0.##", CultureInfo.InvariantCulture))))));
            }
            return new XDocument(new XDeclaration("1.0", "utf-8", null), root).Declaration + "\n" + root + "\n";
        }

        /// <summary>Expands by direction: two for a two-way link, one for a one-way link.</summary>
        public IEnumerable<CmapcRoute> Routes()
        {
            for (int i = 0; i < Links.Count; i++)
            {
                CmapcLink link = Links[i];
                yield return new CmapcRoute(link.Map, link.Lp, link.ToMap, link.ToLp, i);
                if (!link.OneWay) yield return new CmapcRoute(link.ToMap, link.ToLp, link.Map, link.Lp, i);
            }
        }

        /// <summary>The transition starting from (map, lp); null when there is none.</summary>
        public CmapcRoute FindRoute(string map, string lp)
            => Routes().FirstOrDefault(r => r.Map == map && r.Lp == lp);

        /// <summary>
        /// Checks the connection rules. <paramref name="lookup"/> finds a map document by map key and returns null when not found;
        /// passing null skips checking whether maps and markers exist (only the rules of the links themselves are checked).
        /// Links with their own errors (missing endpoint, both ends on the same map, endpoint does not exist, start is not an exit, edge exit not landing on the opposite side) are removed first,
        /// and the rest are checked for start-point conflicts in registration order; removed links do not occupy start points.
        /// </summary>
        public List<CmapcDiagnostic> Validate(Func<string, CmapDocument> lookup)
        {
            var diagnostics = new List<CmapcDiagnostic>();
            // Links with their own errors are recorded here. They do not occupy start points, otherwise one invalid link would push out a valid link on the same exit.
            var invalid = new HashSet<int>();
            for (int i = 0; i < Links.Count; i++)
            {
                CmapcLink link = Links[i];
                string name = link.Describe();
                if (string.IsNullOrWhiteSpace(link.Map) || string.IsNullOrWhiteSpace(link.Lp)
                    || string.IsNullOrWhiteSpace(link.ToMap) || string.IsNullOrWhiteSpace(link.ToLp))
                {
                    diagnostics.Add(CmapcDiagnostic.Error(i, "Link " + (i + 1) + " is missing a map or label point key."));
                    invalid.Add(i);
                    continue;
                }
                if (link.Map == link.ToMap)
                {
                    diagnostics.Add(CmapcDiagnostic.Error(i, name + ": both ends are on map '" + link.Map + "'. Links connect two different maps."));
                    invalid.Add(i);
                    continue;
                }

                if (lookup != null)
                {
                    // Check both ends; an error on the first end must not skip errors on the second.
                    bool fromBad = CheckEnd(lookup, link.Map, link.Lp, i, name, diagnostics);
                    bool toBad = CheckEnd(lookup, link.ToMap, link.ToLp, i, name, diagnostics);
                    if (fromBad || toBad) invalid.Add(i);
                }
            }

            // First pass: the start must be an exit, and an edge exit may only land on the opposite side. Both errors also invalidate the link.
            // Links already recorded for invalid endpoints are still checked, so the author sees all problems of a link at once.
            foreach (CmapcRoute route in Routes())
            {
                CmapcLink link = Links[route.LinkIndex];
                if (string.IsNullOrWhiteSpace(route.Map) || string.IsNullOrWhiteSpace(route.Lp) || link.Map == link.ToMap) continue;
                string name = link.Describe();
                CmapcEndpointKind kind = CmapcEndpoints.Classify(route.Lp);
                if (kind == CmapcEndpointKind.Other)
                {
                    diagnostics.Add(CmapcDiagnostic.Error(route.LinkIndex, name + ": '" + route.Lp + "' is not an exit (ExitL/T/R/B_ or ExitD_), so the player cannot leave through it."
                        + (link.OneWay ? "" : " Make the link one-way, starting from the exit.")));
                    invalid.Add(route.LinkIndex);
                    continue;
                }
                if (kind == CmapcEndpointKind.Edge)
                {
                    CmapcEndpoints.TryParseEdge(route.Lp, out char side, out _);
                    if (!CmapcEndpoints.TryParseEdge(route.ToLp, out char toSide, out _) || toSide != CmapcEndpoints.Opposite(side))
                    {
                        diagnostics.Add(CmapcDiagnostic.Error(route.LinkIndex, name + ": the edge exit '" + route.Lp + "' must land on an Exit"
                            + CmapcEndpoints.Opposite(side) + "_ edge exit of the other map, not on '" + route.ToLp + "'."));
                        invalid.Add(route.LinkIndex);
                    }
                }
            }

            // Second pass: each start point may lead to only one place; checked only among the remaining links.
            var departures = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (CmapcRoute route in Routes())
            {
                if (invalid.Contains(route.LinkIndex)) continue;
                CmapcLink link = Links[route.LinkIndex];
                if (string.IsNullOrWhiteSpace(route.Map) || string.IsNullOrWhiteSpace(route.Lp) || link.Map == link.ToMap) continue;
                string name = link.Describe();
                string key = route.Map + "\n" + route.Lp;
                if (departures.TryGetValue(key, out int first))
                {
                    if (first != route.LinkIndex)
                        diagnostics.Add(CmapcDiagnostic.Error(route.LinkIndex, name + ": '" + route.Map + "/" + route.Lp + "' already leads somewhere (link " + (first + 1) + ")."));
                }
                else
                {
                    departures.Add(key, route.LinkIndex);
                }
            }
            return diagnostics;
        }

        /// <summary>
        /// Writes door links starting from <paramref name="map"/> into the door's description: <c>goto &lt;target map&gt;</c> and <c>jump_at &lt;landing point&gt;</c>,
        /// replacing existing lines of these two. Returns the number of doors changed. Call before compiling the map; edge exits are not handled here (the runtime patch finds landing points from the connection graph).
        /// </summary>
        public int ApplyDoors(CmapDocument map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            int changed = 0;
            foreach (CmapcRoute route in Routes())
            {
                if (route.Map != map.Key || CmapcEndpoints.Classify(route.Lp) != CmapcEndpointKind.Door) continue;
                foreach (CmapElement door in map.Layers.SelectMany(l => l.Elements)
                             .Where(e => e.Kind == CmapElementKind.LabelPoint && e.Key == route.Lp))
                {
                    door.Comment = CmapcMeta.SetLine(CmapcMeta.SetLine(door.Comment, "goto", route.ToMap), "jump_at", route.ToLp);
                    changed++;
                }
            }
            return changed;
        }

        // Returns whether an Error diagnostic was added this time (map or marker does not exist); the caller then records the link as invalid.
        private static bool CheckEnd(Func<string, CmapDocument> lookup, string mapKey, string lp, int index, string name, List<CmapcDiagnostic> diagnostics)
        {
            CmapDocument map = lookup(mapKey);
            if (map == null)
            {
                diagnostics.Add(CmapcDiagnostic.Error(index, name + ": map '" + mapKey + "' is not in the project."));
                return true;
            }
            bool found = map.Layers.Any(l => l.Elements.Any(e => e.Kind == CmapElementKind.LabelPoint && e.Key == lp));
            if (found) return false;
            diagnostics.Add(CmapcDiagnostic.Error(index, name + ": map '" + mapKey + "' has no label point '" + lp + "'."));
            return true;
        }

        private static string Attr(XElement element, string name) => ((string)element.Attribute(name) ?? "").Trim();

        private static double Number(XElement element, string name)
            => double.TryParse((string)element.Attribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0;
    }

    /// <summary>A link. When two-way, starting from either end lands at the other.</summary>
    public sealed class CmapcLink
    {
        public string Map { get; set; } = "";
        public string Lp { get; set; } = "";
        public string ToMap { get; set; } = "";
        public string ToLp { get; set; } = "";
        public bool OneWay { get; set; }

        public string Describe() => Map + "/" + Lp + (OneWay ? " -> " : " <-> ") + ToMap + "/" + ToLp;
    }

    /// <summary>One directed transition: from (Map, Lp) to (ToMap, ToLp). LinkIndex points back into <see cref="CmapcDocument.Links"/>.</summary>
    public sealed class CmapcRoute
    {
        public CmapcRoute(string map, string lp, string toMap, string toLp, int linkIndex)
        {
            Map = map;
            Lp = lp;
            ToMap = toMap;
            ToLp = toLp;
            LinkIndex = linkIndex;
        }

        public string Map { get; }
        public string Lp { get; }
        public string ToMap { get; }
        public string ToLp { get; }
        public int LinkIndex { get; }
    }

    /// <summary>Position of a map node in the editor (pixels); not read by the game.</summary>
    public sealed class CmapcNodePosition
    {
        public string Map { get; set; } = "";
        public double X { get; set; }
        public double Y { get; set; }
    }

    public enum CmapcEndpointKind
    {
        /// <summary>Plain marker; can only be a landing point.</summary>
        Other,
        /// <summary>Edge exit ExitL_/ExitT_/ExitR_/ExitB_.</summary>
        Edge,
        /// <summary>Door ExitD_.</summary>
        Door,
    }

    /// <summary>Tells exit kinds apart by marker key prefix, same rules as vanilla M2LpMapTransfer's RegTransferLp and RegTransferDoorLp: the name is the first run of non-whitespace characters after the prefix.</summary>
    public static class CmapcEndpoints
    {
        private static readonly Regex EdgePattern = new Regex(@"^Exit([LTRB])_(\S+)", RegexOptions.CultureInvariant);
        private static readonly Regex DoorPattern = new Regex(@"^ExitD_(\S+)", RegexOptions.CultureInvariant);

        public static CmapcEndpointKind Classify(string lpKey)
        {
            if (string.IsNullOrEmpty(lpKey)) return CmapcEndpointKind.Other;
            if (EdgePattern.IsMatch(lpKey)) return CmapcEndpointKind.Edge;
            if (DoorPattern.IsMatch(lpKey)) return CmapcEndpointKind.Door;
            return CmapcEndpointKind.Other;
        }

        /// <summary>Direction letter (L/T/R/B) and name of an edge exit: <c>ExitR_east</c> gives 'R' and "east". Returns false when not an edge exit.</summary>
        public static bool TryParseEdge(string lpKey, out char side, out string name)
        {
            Match match = EdgePattern.Match(lpKey ?? "");
            side = match.Success ? match.Groups[1].Value[0] : '\0';
            name = match.Success ? match.Groups[2].Value : "";
            return match.Success;
        }

        /// <summary>Opposite side: L to R, T to B.</summary>
        public static char Opposite(char side)
        {
            switch (side)
            {
                case 'L': return 'R';
                case 'R': return 'L';
                case 'T': return 'B';
                case 'B': return 'T';
                default: return '\0';
            }
        }
    }

    public enum CmapcSeverity
    {
        Error,
        Warning,
    }

    public sealed class CmapcDiagnostic
    {
        private CmapcDiagnostic(CmapcSeverity severity, int linkIndex, string message)
        {
            Severity = severity;
            LinkIndex = linkIndex;
            Message = message;
        }

        public CmapcSeverity Severity { get; }

        /// <summary>Index of the problem link in <see cref="CmapcDocument.Links"/>.</summary>
        public int LinkIndex { get; }

        public string Message { get; }

        public static CmapcDiagnostic Error(int linkIndex, string message) => new CmapcDiagnostic(CmapcSeverity.Error, linkIndex, message);

        public static CmapcDiagnostic Warning(int linkIndex, string message) => new CmapcDiagnostic(CmapcSeverity.Warning, linkIndex, message);

        public override string ToString() => Severity + ": " + Message;
    }

    /// <summary>Reads and writes a marker description (META) by line: each line is "key args...".</summary>
    public static class CmapcMeta
    {
        /// <summary>Replaces the <paramref name="key"/> line with "key value" (appended if missing); extra lines with the same key are removed.</summary>
        public static string SetLine(string comment, string key, string value)
        {
            var lines = (comment ?? "").Replace("\r\n", "\n").Split('\n').ToList();
            int at = -1;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                if (!IsKey(lines[i], key)) continue;
                if (at >= 0) lines.RemoveAt(at);
                at = i;
            }
            string line = key + " " + value;
            if (at >= 0) lines[at] = line;
            else
            {
                if (lines.Count == 1 && lines[0].Length == 0) lines.Clear();
                lines.Add(line);
            }
            return string.Join("\n", lines);
        }

        /// <summary>Gets the argument part of the <paramref name="key"/> line; null when missing.</summary>
        public static string GetLine(string comment, string key)
        {
            foreach (string raw in (comment ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                if (IsKey(raw, key)) return raw.Trim().Length > key.Length ? raw.Trim().Substring(key.Length).Trim() : "";
            }
            return null;
        }

        private static bool IsKey(string line, string key)
        {
            string t = (line ?? "").Trim();
            return t == key || (t.StartsWith(key, StringComparison.Ordinal) && t.Length > key.Length && char.IsWhiteSpace(t[key.Length]));
        }
    }
}
