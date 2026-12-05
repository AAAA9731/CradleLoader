using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace CradleLoader.Map.Internal
{
    internal static class MapPersistence
    {
        static readonly UTF8Encoding Utf8 = new(false, true);
        const string OwnershipHeader = "CradleLoader.Map owned TMAP v1";

        // 所有权标记 <文件>.cl-map 共三行：头、key、写入内容的 SHA-256。
        // 内容对不上（比如游戏更新带来了同名地图）则视为非自己写的，不覆盖也不删。
        static string Marker(string key, byte[] content) => OwnershipHeader + "\n" + key + "\n" + Hash(content) + "\n";

        /// <summary>
        /// <paramref name="path"/> 是不是 CradleLoader 写的：标记的头和 key 对得上，且文件内容与标记里的哈希一致。
        /// 旧版标记没有哈希时只看头和 key；文件不存在时只看标记。
        /// </summary>
        static bool IsOwned(string path, string key)
        {
            string markerPath = path + ".cl-map";
            if (!File.Exists(markerPath)) return false;
            string[] lines = File.ReadAllText(markerPath, Utf8).Split('\n');
            if (lines.Length < 2 || lines[0] != OwnershipHeader || lines[1] != key) return false;
            if (lines.Length < 3 || lines[2].Length == 0 || !File.Exists(path)) return true;
            return string.Equals(lines[2], Hash(File.ReadAllBytes(path)), StringComparison.Ordinal);
        }

        static string Hash(byte[] content)
        {
            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(content)).Replace("-", "");
        }

        internal static string PersistNew(string key, byte[] body)
        {
            string directory = Path.Combine(Application.streamingAssetsPath, "m2d");
            if (!Directory.Exists(directory))
            {
                throw new DirectoryNotFoundException($"Game map directory does not exist: {directory}.");
            }

            string mapPath = Path.Combine(directory, key + ".tmap");
            string listPath = Path.Combine(directory, "__m2d_list.dat");
            if (File.Exists(mapPath))
            {
                throw new IOException($"Refusing to overwrite an existing map file: {mapPath}.");
            }
            if (!File.Exists(listPath))
            {
                throw new FileNotFoundException("The game's map list was not found.", listPath);
            }

            string[] existing = File.ReadAllLines(listPath, Utf8);
            if (existing.Any(line => string.Equals(line.Trim(), key, StringComparison.Ordinal)))
            {
                throw new IOException($"Map key already exists in __m2d_list.dat: {key}.");
            }

            AtomicCreate(mapPath, body);
            try
            {
                string newline = DetectNewline(File.ReadAllText(listPath, Utf8));
                string list = string.Join(newline, existing);
                if (list.Length > 0 && !list.EndsWith(newline, StringComparison.Ordinal))
                {
                    list += newline;
                }
                list += key + newline;
                AtomicReplace(listPath, Utf8.GetBytes(list));
            }
            catch (Exception ex)
            {
                throw new IOException(
                    $"The map file was created, but __m2d_list.dat could not be updated. The orphan file is: {mapPath}.", ex);
            }

            return mapPath;
        }

        /// <summary>写入 .cmap 管理的 TMAP；替换时校验所有权 sidecar。</summary>
        internal static string PersistOwned(string key, byte[] body)
        {
            string directory = Path.Combine(Application.streamingAssetsPath, "m2d");
            if (!Directory.Exists(directory))
                throw new DirectoryNotFoundException($"Game map directory does not exist: {directory}.");

            string mapPath = Path.Combine(directory, key + ".tmap");
            string ownerPath = mapPath + ".cl-map";
            string listPath = Path.Combine(directory, "__m2d_list.dat");
            if (!File.Exists(listPath))
                throw new FileNotFoundException("The game's map list was not found.", listPath);

            string expectedOwner = Marker(key, body);
            bool mapExists = File.Exists(mapPath);
            bool ownerMatches = IsOwned(mapPath, key);
            if (mapExists && !ownerMatches)
                throw new IOException($"Refusing to overwrite a map not owned by CradleLoader.Map: {mapPath}.");

            string[] existing = File.ReadAllLines(listPath, Utf8);
            bool listed = existing.Any(line => string.Equals(line.Trim(), key, StringComparison.Ordinal));
            if (!mapExists && listed && !ownerMatches)
            {
                // 列表里有这个 key，却既没有 .tmap 也没有 .csv：原版读不到本体，视为装过之后文件被删留下的空条目，直接复用。
                if (File.Exists(Path.Combine(directory, key + ".csv")))
                    throw new IOException($"Map key already belongs to the game's map list: {key}.");
                Plugin.Logger.LogInfo($"[CradleLoader.Map] Reusing the map list entry '{key}', which has no map file.");
            }

            if (mapExists) AtomicReplace(mapPath, body);
            else AtomicCreate(mapPath, body);

            try
            {
                if (File.Exists(ownerPath)) AtomicReplace(ownerPath, Utf8.GetBytes(expectedOwner));
                else AtomicCreate(ownerPath, Utf8.GetBytes(expectedOwner));

                if (!listed)
                {
                    string original = File.ReadAllText(listPath, Utf8);
                    string newline = DetectNewline(original);
                    string list = original;
                    if (list.Length > 0 && !list.EndsWith(newline, StringComparison.Ordinal)) list += newline;
                    list += key + newline;
                    AtomicReplace(listPath, Utf8.GetBytes(list));
                }
            }
            catch (Exception ex)
            {
                throw new IOException($"The .cmap TMAP was written, but its ownership/list metadata failed: {mapPath}.", ex);
            }

            return mapPath;
        }

        /// <summary>
        /// 写入或删除 .cmap 的地图脚本 m2d/&lt;key&gt;.cmd（UTF-8 无 BOM）。游戏进图时现读这个文件（M2DBase.readMapEventContent），不缓存。
        /// 只动带所有权 sidecar（.cmd.cl-map）的脚本；脚本为空时删除自己写过的那份。
        /// </summary>
        internal static void PersistOwnedScript(string key, string script)
        {
            string directory = Path.Combine(Application.streamingAssetsPath, "m2d");
            string scriptPath = Path.Combine(directory, key + ".cmd");
            string ownerPath = scriptPath + ".cl-map";
            bool exists = File.Exists(scriptPath);
            bool owned = IsOwned(scriptPath, key);

            if (string.IsNullOrEmpty(script))
            {
                if (exists && owned) File.Delete(scriptPath);
                if (owned) File.Delete(ownerPath);
                return;
            }

            if (exists && !owned)
                throw new IOException($"Refusing to overwrite a map script not owned by CradleLoader.Map: {scriptPath}.");
            byte[] body = Utf8.GetBytes(script);
            if (exists) AtomicReplace(scriptPath, body);
            else AtomicCreate(scriptPath, body);
            string expectedOwner = Marker(key, body);
            if (File.Exists(ownerPath)) AtomicReplace(ownerPath, Utf8.GetBytes(expectedOwner));
            else AtomicCreate(ownerPath, Utf8.GetBytes(expectedOwner));
        }

        /// <summary>
        /// 卸掉一张 .cmap 装过的图：先删带所有权 sidecar 的脚本；本体归 CradleLoader 所有时再删本体和 sidecar，并把 key 从原版地图列表里拿掉。
        /// 本体不归 CradleLoader 所有时不动本体和列表。返回本体是否归 CradleLoader 所有（是则已删）。
        /// </summary>
        internal static bool RemoveOwned(string key)
        {
            string directory = Path.Combine(Application.streamingAssetsPath, "m2d");
            string mapPath = Path.Combine(directory, key + ".tmap");
            string scriptPath = Path.Combine(directory, key + ".cmd");
            bool Owned(string path) => IsOwned(path, key);

            if (Owned(scriptPath))
            {
                if (File.Exists(scriptPath)) File.Delete(scriptPath);
                File.Delete(scriptPath + ".cl-map");
            }
            if (!Owned(mapPath)) return false;

            if (File.Exists(mapPath)) File.Delete(mapPath);
            File.Delete(mapPath + ".cl-map");

            string listPath = Path.Combine(directory, "__m2d_list.dat");
            if (File.Exists(listPath))
            {
                string original = File.ReadAllText(listPath, Utf8);
                string newline = DetectNewline(original);
                string[] lines = original.Split(new[] { newline }, StringSplitOptions.None);
                string[] kept = lines.Where(line => !string.Equals(line.Trim(), key, StringComparison.Ordinal)).ToArray();
                if (kept.Length != lines.Length) AtomicReplace(listPath, Utf8.GetBytes(string.Join(newline, kept)));
            }
            return true;
        }

        static void AtomicCreate(string path, byte[] content)
        {
            string temporary = path + ".cl-" + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, content);
                File.Move(temporary, path);
            }
            finally
            {
                TryDeleteTemporary(temporary);
            }
        }

        static void AtomicReplace(string path, byte[] content)
        {
            // 内容相同时不写：世界就绪时会重装登记图，多数时候文件没变。
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(content)) return;

            string temporary = path + ".cl-" + Guid.NewGuid().ToString("N") + ".tmp";
            string backup = path + ".cl-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
            try
            {
                File.WriteAllBytes(temporary, content);
                File.Replace(temporary, path, backup, true);
                // File.Replace 的备份只在替换时兜底，成功后删除，免得 m2d/ 下留下 .bak。
                TryDeleteTemporary(backup);
            }
            finally
            {
                TryDeleteTemporary(temporary);
            }
        }

        static string DetectNewline(string value)
            => value.Contains("\r\n") ? "\r\n" : "\n";

        static void TryDeleteTemporary(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                // 尽力清理，不掩盖写入或替换时的异常。
            }
        }
    }
}
