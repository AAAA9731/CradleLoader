using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CradleLoader.Map.Authoring;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// 启动时扫描 <see cref="CLCmapAttribute"/> 和 <see cref="CLCmapConnectionsAttribute"/>，登记地图并合并连接图。
    /// 只在 Plugin.Start 里扫描一次。
    /// </summary>
    internal static class MapRegistry
    {
        const string Tag = "[CradleLoader.Map]";
        const string XmlProperty = "Xml";

        internal sealed class Registered
        {
            internal string Key;
            internal Assembly Owner;
            internal string Xml;
            internal CmapDocument Document;
        }

        static readonly Dictionary<string, Registered> maps = new(StringComparer.Ordinal);
        static readonly List<string> connectionNotes = new();
        static readonly Dictionary<CmapcLink, string> linkOwners = new();
        static CmapcDocument connections = new();

        /// <summary>登记的地图，按 key 排序。</summary>
        internal static IReadOnlyList<Registered> Maps
            => maps.Values.OrderBy(m => m.Key, StringComparer.Ordinal).ToArray();

        /// <summary>合并后、已通过 <see cref="CmapcDocument.Validate"/> 的连接图；出错的 link 已去掉。</summary>
        internal static CmapcDocument Connections => connections;

        /// <summary>被跳过的 link 和原因，每条一行。</summary>
        internal static IReadOnlyList<string> SkippedLinks => connectionNotes;

        internal static Registered Find(string key)
            => key != null && maps.TryGetValue(key, out Registered registered) ? registered : null;

        internal static CmapcRoute FindRoute(string map, string lp) => connections.FindRoute(map, lp);

        /// <summary>路线所在的那条连接是哪个模组登记的；取不到时为 null。</summary>
        internal static string OwnerOfRoute(CmapcRoute route)
        {
            if (route == null || route.LinkIndex < 0 || route.LinkIndex >= connections.Links.Count) return null;
            return linkOwners.TryGetValue(connections.Links[route.LinkIndex], out string owner) ? owner : null;
        }

        /// <summary>连接图里涉及的地图 key（两端都是登记图）。</summary>
        internal static IEnumerable<string> ConnectedMapKeys()
            => connections.Links.SelectMany(l => new[] { l.Map, l.ToMap }).Distinct(StringComparer.Ordinal).ToArray();

        internal static void ScanAll()
        {
            maps.Clear();
            connectionNotes.Clear();
            linkOwners.Clear();
            connections = new CmapcDocument();

            var links = new List<CmapcLink>();
            foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies)
            {
                string source = Loader.ModulesAPI.ModNameOf(assembly) ?? assembly.GetName().Name;
                bool connectionsFound = false;
                foreach (Type type in CLAPI.Types.Of(assembly))
                {
                    try
                    {
                        if (type.GetCustomAttribute<CLCmapAttribute>(false) != null)
                        {
                            RegisterMap(type, assembly, source);
                        }
                        if (type.GetCustomAttribute<CLCmapConnectionsAttribute>(false) != null)
                        {
                            if (connectionsFound)
                            {
                                Errors.ErrorLog.ReportContent(source, $"{Tag} [CLCmapConnections] {type.FullName} is ignored: {source} already has a connections class.");
                                continue;
                            }
                            connectionsFound = true;
                            ReadConnections(type, source, links);
                        }
                    }
                    catch (Exception ex)
                    {
                        CLAPI.Errors.Report(ex, $"scanning {type.FullName} from {source}");
                    }
                }
            }

            Merge(links);
            Plugin.Logger.LogInfo($"{Tag} Registered {maps.Count} .cmap map(s) and {connections.Links.Count} connection(s).");
        }

        static void RegisterMap(Type type, Assembly assembly, string source)
        {
            string who = $"[CLCmap] {type.FullName} ({source})";
            string xml = ReadXml(type, who, source);
            if (xml == null) return;

            CmapDocument document;
            try
            {
                document = CmapDocument.Parse(xml, type.Name + ".cmap");
            }
            catch (Exception ex)
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: the XML does not parse: {ex.Message}");
                return;
            }

            if (maps.TryGetValue(document.Key, out Registered existing))
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: key '{document.Key}' is already registered by {existing.Owner.GetName().Name}.");
                return;
            }

            maps[document.Key] = new Registered
            {
                Key = document.Key,
                Owner = assembly,
                Xml = xml,
                Document = document,
            };
        }

        static void ReadConnections(Type type, string source, List<CmapcLink> links)
        {
            string who = $"[CLCmapConnections] {type.FullName} ({source})";
            string xml = ReadXml(type, who, source);
            if (xml == null) return;

            try
            {
                CmapcDocument document = CmapcDocument.Parse(xml, type.Name + ".cmapc");
                links.AddRange(document.Links);
                foreach (CmapcLink link in document.Links)
                {
                    linkOwners[link] = source;
                }
            }
            catch (Exception ex)
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: the XML does not parse: {ex.Message}");
            }
        }

        static string ReadXml(Type type, string who, string source)
        {
            PropertyInfo property = type.GetProperty(XmlProperty, BindingFlags.Public | BindingFlags.Static);
            if (property == null || property.PropertyType != typeof(string))
            {
                Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: it needs a public static string {XmlProperty} property.");
                return null;
            }

            try
            {
                string xml = property.GetValue(null) as string;
                if (xml == null)
                {
                    Errors.ErrorLog.ReportContent(source, $"{Tag} {who} is rejected: {XmlProperty} returned null.");
                }
                return xml;
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, $"reading {XmlProperty} of {type.FullName} from {source}");
                return null;
            }
        }

        /// <summary>
        /// 合并所有程序集的 link，去掉 <see cref="CmapcDiagnostic"/> 报错的 link。先出现的 link 保留，后面冲突的被跳过。
        /// </summary>
        static void Merge(List<CmapcLink> links)
        {
            var merged = new CmapcDocument();
            merged.Links.AddRange(links);
            Func<string, CmapDocument> lookup = key => Find(key)?.Document;

            while (true)
            {
                List<CmapcDiagnostic> diagnostics = merged.Validate(lookup);
                List<CmapcDiagnostic> errors = diagnostics.Where(d => d.Severity == CmapcSeverity.Error).ToList();
                foreach (CmapcDiagnostic warning in diagnostics.Where(d => d.Severity != CmapcSeverity.Error))
                {
                    Plugin.Logger.LogWarning($"{Tag} {warning}");
                }
                if (errors.Count == 0) break;

                foreach (CmapcDiagnostic error in errors)
                {
                    string note = merged.Links[error.LinkIndex].Describe() + ": " + error.Message;
                    connectionNotes.Add(note);
                    linkOwners.TryGetValue(merged.Links[error.LinkIndex], out string owner);
                    Errors.ErrorLog.ReportContent(owner, $"{Tag} Skipped connection {note}");
                }
                foreach (int index in errors.Select(e => e.LinkIndex).Distinct().OrderByDescending(i => i))
                {
                    merged.Links.RemoveAt(index);
                }
            }

            connections = merged;
        }
    }
}
