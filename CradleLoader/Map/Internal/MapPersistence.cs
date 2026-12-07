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

        // Ownership marker <file>.cl-map has three lines: header, key, SHA-256 of the written content.
        // If the content does not match (e.g. a game update brought a map with the same name), it is treated as not ours: neither overwritten nor deleted.
        static string Marker(string key, byte[] content) => OwnershipHeader + "\n" + key + "\n" + Hash(content) + "\n";

        /// <summary>
        /// Whether <paramref name="path"/> was written by CradleLoader: the marker's header and key match, and the file content matches the hash in the marker.
        /// Old markers without a hash check only header and key; when the file does not exist only the marker is checked.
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

        /// <summary>Writes a TMAP managed by .cmap; checks the ownership sidecar when replacing.</summary>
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
                // The key is in the list but there is neither .tmap nor .csv: vanilla cannot read the body; treated as an empty entry left after an installed file was deleted, and reused.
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
        /// Writes or deletes the map script m2d/&lt;key&gt;.cmd of a .cmap (UTF-8 without BOM). The game reads this file fresh on entering the map (M2DBase.readMapEventContent), without caching.
        /// Only touches scripts with an ownership sidecar (.cmd.cl-map); an empty script deletes the copy written earlier.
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
        /// Uninstalls a map installed from a .cmap: first deletes the script with an ownership sidecar; when CradleLoader owns the body, also deletes the body and sidecar and removes the key from the vanilla map list.
        /// When CradleLoader does not own the body, the body and list are left alone. Returns whether CradleLoader owned the body (if so, it was deleted).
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
            // Do not write identical content: registered maps are reinstalled when the world is ready, and most of the time the file has not changed.
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(content)) return;

            string temporary = path + ".cl-" + Guid.NewGuid().ToString("N") + ".tmp";
            string backup = path + ".cl-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
            try
            {
                File.WriteAllBytes(temporary, content);
                File.Replace(temporary, path, backup, true);
                // The File.Replace backup is only a safety net during replacement and is deleted on success, so no .bak is left under m2d/.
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
                // Best-effort cleanup; does not mask exceptions from writing or replacing.
            }
        }
    }
}
