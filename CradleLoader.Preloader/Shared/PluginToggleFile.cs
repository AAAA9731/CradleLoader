using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CradleLoader.Loader.Packages
{
    /// <summary>
    /// 插件启停请求文件（<see cref="ModLayout.PluginTogglesFile"/>）：玩家在模组管理页确定后由 CradleLoader 本体写，
    /// 预加载器下次启动时（BepInEx 加载插件之前）照着改名、然后删掉。游戏运行时插件 dll 已经加载，不能当场改名。
    /// 预加载器与 CradleLoader 本体共用这一份源文件。
    /// </summary>
    internal static class PluginToggleFile
    {
        /// <summary>
        /// 读请求：相对 <c>BepInEx/plugins/</c> 的路径（<c>/</c> 分隔，以 <c>.dll</c> 结尾，不带 <c>.disabled</c>）→ 要不要启用。
        /// 文件不存在时返回空表；读不出来时抛异常。
        /// </summary>
        internal static Dictionary<string, bool> Read(string path)
        {
            var requests = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path))
            {
                return requests;
            }

            XElement root;
            using (FileStream stream = File.OpenRead(path))
            {
                root = XDocument.Load(stream).Root;
            }

            if (root?.Name.LocalName != "PluginToggles")
            {
                throw new InvalidDataException($"{path} is not a plugin toggle request file.");
            }

            foreach (XElement element in root.Elements("Toggle"))
            {
                string relative = (string)element.Attribute("Path");
                bool? enabled = (bool?)element.Attribute("Enabled");
                if (!string.IsNullOrEmpty(relative) && enabled != null)
                {
                    requests[relative] = enabled.Value;
                }
            }

            return requests;
        }

        /// <summary>写请求（先写临时文件再替换，写到一半出错不会留下半个文件）；没有请求时删掉文件。</summary>
        internal static void Write(string path, IReadOnlyDictionary<string, bool> requests)
        {
            if (requests.Count == 0)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                return;
            }

            var root = new XElement("PluginToggles",
                requests.OrderBy(r => r.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(r => new XElement("Toggle", new XAttribute("Path", r.Key), new XAttribute("Enabled", r.Value))));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            var settings = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };
            using (XmlWriter writer = XmlWriter.Create(temp, settings))
            {
                new XDocument(root).Save(writer);
            }

            // 旧文件在时用 File.Replace，同一卷上一步换过去，失败时旧文件还完整（先删再移，中间出错就没有请求文件了）。
            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }
        }
    }
}
