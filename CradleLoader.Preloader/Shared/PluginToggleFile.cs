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
    /// Plugin enable/disable request file (<see cref="ModLayout.PluginTogglesFile"/>): written by CradleLoader after the player confirms in the mod manager;
    /// on next launch (before BepInEx loads plugins) the preloader renames files accordingly and deletes it. Plugin dlls are already loaded while the game runs, so they cannot be renamed on the spot.
    /// Shared source file between the preloader and CradleLoader.
    /// </summary>
    internal static class PluginToggleFile
    {
        /// <summary>
        /// Reads requests: path relative to <c>BepInEx/plugins/</c> (<c>/</c>-separated, ending with <c>.dll</c>, without <c>.disabled</c>) → whether to enable.
        /// Returns an empty list when the file does not exist; throws when it cannot be read.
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

        /// <summary>Writes requests (temp file then replace, so an error halfway never leaves half a file); deletes the file when there are no requests.</summary>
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

            // When the old file exists, File.Replace swaps it in one step on the same volume and keeps the old file intact on failure (delete-then-move would leave no request file if it failed in between).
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
