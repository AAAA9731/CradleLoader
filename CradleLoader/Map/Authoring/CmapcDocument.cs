// 编辑器和加载器共用这份代码。这里关闭可空注解，可能为 null 的返回值在 summary 里写明。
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
    /// .cmapc：一个项目里自定义地图之间的转场连接图，每个项目只有一份。编辑器存盘、生成器和游戏读取共用这份代码。
    /// 每条 <see cref="CmapcLink"/> 连两个标记点（地图 key + 标记点 key），默认双向。
    /// 边缘出口（<c>ExitL_/ExitT_/ExitR_/ExitB_</c>）只能连对边的边缘出口（右连左、下连上）；
    /// 门（<c>ExitD_</c>）可以连到任意标记点；其它标记点只能当落点，所以只能出现在单向连接的终点。
    /// </summary>
    public sealed class CmapcDocument
    {
        public const int CurrentVersion = 1;
        public const string Extension = ".cmapc";

        public int Version { get; set; } = CurrentVersion;
        public List<CmapcLink> Links { get; } = new List<CmapcLink>();

        /// <summary>编辑器里各地图节点的位置，游戏不读。</summary>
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

        /// <summary>按走向展开：双向连接给两条，单向给一条。</summary>
        public IEnumerable<CmapcRoute> Routes()
        {
            for (int i = 0; i < Links.Count; i++)
            {
                CmapcLink link = Links[i];
                yield return new CmapcRoute(link.Map, link.Lp, link.ToMap, link.ToLp, i);
                if (!link.OneWay) yield return new CmapcRoute(link.ToMap, link.ToLp, link.Map, link.Lp, i);
            }
        }

        /// <summary>从 (map, lp) 出发的那条转场；没有时返回 null。</summary>
        public CmapcRoute FindRoute(string map, string lp)
            => Routes().FirstOrDefault(r => r.Map == map && r.Lp == lp);

        /// <summary>
        /// 检查连接规则。<paramref name="lookup"/> 按地图 key 找地图文档，找不到返回 null；
        /// 传 null 时不检查地图和标记点是否存在（只查连接本身的规则）。
        /// 先剔除自身有错的连接（缺端点、两端同图、端点不存在、出发点不是出口、边缘出口没落到对边），
        /// 剩下的按登记顺序查出发点冲突；被剔除的连接不占出发点。
        /// </summary>
        public List<CmapcDiagnostic> Validate(Func<string, CmapDocument> lookup)
        {
            var diagnostics = new List<CmapcDiagnostic>();
            // 自身有错的连接记在这里。它们不参与出发点占用，否则一条无效连接会挤掉同一出口上的有效连接。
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
                    // 两端都要查，不能因为第一端有错就跳过第二端的报错。
                    bool fromBad = CheckEnd(lookup, link.Map, link.Lp, i, name, diagnostics);
                    bool toBad = CheckEnd(lookup, link.ToMap, link.ToLp, i, name, diagnostics);
                    if (fromBad || toBad) invalid.Add(i);
                }
            }

            // 第一遍：出发点必须是出口，边缘出口只能落到对边。这两种错同样让连接失效。
            // 已经因为端点无效记过的连接也照查，作者一次看到这条连接的全部问题。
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

            // 第二遍：每个出发点只能去一个地方，只在剩下的连接之间查。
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
        /// 把从 <paramref name="map"/> 出发的门连接写进门的说明：<c>goto &lt;目标地图&gt;</c> 和 <c>jump_at &lt;落点&gt;</c>，
        /// 原有的这两行被替换。返回改动的门数。编译地图前调用；边缘出口不在这里处理（运行时补丁按连接图找落点）。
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

        // 返回这次是否加了 Error 级诊断（地图不存在或标记点不存在），调用方据此把连接记为无效。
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

    /// <summary>一条连接。双向时从任一端出发都会落到另一端。</summary>
    public sealed class CmapcLink
    {
        public string Map { get; set; } = "";
        public string Lp { get; set; } = "";
        public string ToMap { get; set; } = "";
        public string ToLp { get; set; } = "";
        public bool OneWay { get; set; }

        public string Describe() => Map + "/" + Lp + (OneWay ? " -> " : " <-> ") + ToMap + "/" + ToLp;
    }

    /// <summary>有向的一次转场：从 (Map, Lp) 出发，落到 (ToMap, ToLp)。LinkIndex 指回 <see cref="CmapcDocument.Links"/>。</summary>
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

    /// <summary>编辑器里地图节点的位置（像素），游戏不读。</summary>
    public sealed class CmapcNodePosition
    {
        public string Map { get; set; } = "";
        public double X { get; set; }
        public double Y { get; set; }
    }

    public enum CmapcEndpointKind
    {
        /// <summary>普通标记点，只能当落点。</summary>
        Other,
        /// <summary>边缘出口 ExitL_/ExitT_/ExitR_/ExitB_。</summary>
        Edge,
        /// <summary>门 ExitD_。</summary>
        Door,
    }

    /// <summary>按标记点 key 的前缀区分出口种类，规则同原版 M2LpMapTransfer 的 RegTransferLp、RegTransferDoorLp：名字取前缀后第一段不含空白的字符。</summary>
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

        /// <summary>边缘出口的方向字母（L/T/R/B）和名字：<c>ExitR_east</c> 给出 'R' 和 "east"。不是边缘出口时返回 false。</summary>
        public static bool TryParseEdge(string lpKey, out char side, out string name)
        {
            Match match = EdgePattern.Match(lpKey ?? "");
            side = match.Success ? match.Groups[1].Value[0] : '\0';
            name = match.Success ? match.Groups[2].Value : "";
            return match.Success;
        }

        /// <summary>对边：L 对 R，T 对 B。</summary>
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

        /// <summary>出问题的连接在 <see cref="CmapcDocument.Links"/> 里的下标。</summary>
        public int LinkIndex { get; }

        public string Message { get; }

        public static CmapcDiagnostic Error(int linkIndex, string message) => new CmapcDiagnostic(CmapcSeverity.Error, linkIndex, message);

        public static CmapcDiagnostic Warning(int linkIndex, string message) => new CmapcDiagnostic(CmapcSeverity.Warning, linkIndex, message);

        public override string ToString() => Severity + ": " + Message;
    }

    /// <summary>标记点说明（META）按行读写：每行 "键 参数…"。</summary>
    public static class CmapcMeta
    {
        /// <summary>把 <paramref name="key"/> 这一行换成 "key value"（没有就加到末尾）；同键的多余行删掉。</summary>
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

        /// <summary>取 <paramref name="key"/> 这一行的参数部分；没有时返回 null。</summary>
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
