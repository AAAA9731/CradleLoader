using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CradleLoader.Map.Authoring;
using CradleLoader.Res;
using m2d;
using PixelLiner;
using UnityEngine;
using XX;

namespace CradleLoader.Map.Internal
{
    /// <summary>
    /// Mod images in .cmap: a picture's <c>image="res:relative path"</c>, relative to the mod's Res folder (<c>Res/</c> in the mod package).
    /// <para>
    /// Each image takes a fixed id in the vanilla image table (starting at <see cref="FirstId"/>), recorded in <c>map-images.txt</c> in StateDir, append-only,
    /// so the ids written into TMAP stay the same across sessions. One folder per image, <c>cl_img_&lt;id&gt;/</c>, image name <c>image</c>.
    /// </para>
    /// <para>
    /// Registered the first time each world (M2DBase) uses it: texture → PxlCharacter holding only this image (added to the chip atlas source table) → M2ChipImage (mesh_type 1, empty Meta).
    /// When vanilla reads a map's IMGDIR it adds the folder to the atlas, then draws the image into the atlas and builds meshes for the M2ChipImage the vanilla way. Released when the world unloads.
    /// </para>
    /// Main thread only.
    /// </summary>
    internal static class MapCustomImages
    {
        const string Tag = "[CradleLoader.Map]";

        /// <summary>
        /// First id. Vanilla image ids stay below 12000 (max 11054 in 0.30i); ids allocated by vanilla at runtime count up from the existing maximum and never reach here.
        /// <c>reserveId</c> is not called: raising chips_id_max would make later vanilla allocations land in this range.
        /// </summary>
        internal const uint FirstId = 65536;

        const string DirectoryPrefix = "cl_img_";
        const string ImageName = "image";
        const string TableFileName = "map-images.txt";

        /// <summary>COMPLETE of PxlCharacter's private enum LP.</summary>
        const int LoadPhaseComplete = 128;

        sealed class Registration
        {
            internal uint Id;
            internal PxlCharacter Character;
            internal MImage Image;
            internal IResourceLease<Texture2D> Texture;
        }

        // Persistent id table: key is "assembly name:lowercase path".
        static Dictionary<string, uint> ids;
        static Dictionary<uint, string> keys;
        static uint nextId = FirstId;

        // Images registered in the current world, and failed ones (key → reason; not retried in this world).
        static M2DBase world;
        static readonly Dictionary<uint, Registration> registered = new();
        static readonly Dictionary<string, string> failed = new(StringComparer.Ordinal);

        static readonly Dictionary<Assembly, ModResources> resources = new();

        // Errors already reported; each is reported once per session.
        static readonly HashSet<string> reported = new(StringComparer.Ordinal);

        // PixelLiner is outside the publicize scope; private fields are read by reflection.
        static FieldInfo imageTextureField;
        static FieldInfo sequenceFramesField;
        static FieldInfo loadPhaseField;

        static string TablePath => Path.Combine(CLAPI.Paths.StateDir, TableFileName);

        /// <summary>
        /// Replaces mod images in <paramref name="document"/> (the copy used for compiling) with the registered vanilla form <c>cl_img_&lt;id&gt;/image.png#&lt;id&gt;</c>.
        /// Images that cannot be registered (missing, unreadable, too large) log an error and the element is removed from the copy; the map compiles as usual.
        /// </summary>
        internal static void Apply(M2DBase m2d, CmapDocument document, Assembly owner)
        {
            foreach (CmapLayer layer in document.Layers)
            {
                layer.Elements.RemoveAll(element =>
                {
                    if (!CmapImageSource.IsModImage(element.Image)) return false;

                    string error;
                    Registration entry = owner == null
                        ? Fail("the map has no owning mod to read Res files from", out error)
                        : Register(m2d, owner, element.Image, out error);
                    if (entry != null)
                    {
                        element.Image = SourceOf(entry.Id);
                        return false;
                    }

                    ReportOnce(OwnerNameOf(owner), document.Key + "|" + element.Image,
                        $"{Tag} Map '{document.Key}': picture '{element.Image}' is skipped: {error}");
                    return true;
                });
            }
        }

        /// <summary>
        /// Called before vanilla prepares an atlas folder (patch). When <paramref name="dirname"/> is a mod image folder not yet registered in this world, finds the assembly and path in the id table and registers it.
        /// TMAPs written to disk in earlier sessions (maps installed by <c>LoadAndEnterCmap</c>) also reference these ids, and entering such maps goes through here.
        /// </summary>
        internal static void OnPrepareDirectory(M2ImageAtlas atlas, string dirname)
        {
            if (!TryParseDirectory(dirname, out uint id)) return;
            M2DBase m2d = atlas?.M2D;
            if (m2d == null) return;

            BeginWorld(m2d);
            if (registered.ContainsKey(id)) return;

            LoadTable();
            if (!keys.TryGetValue(id, out string key))
            {
                LogOnce("dir|" + dirname,
                    $"{Tag} Map image folder '{dirname}' is not listed in {TablePath}; its pictures are skipped.");
                return;
            }
            if (failed.ContainsKey(key)) return;

            int colon = key.LastIndexOf(':');
            string assemblyName = key.Substring(0, colon);
            string image = CmapImageSource.ModPrefix + key.Substring(colon + 1);
            Assembly owner = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => string.Equals(a.GetName().Name, assemblyName, StringComparison.Ordinal));
            string error;
            if (owner == null)
            {
                error = "that mod is not loaded.";
                failed[key] = error;
            }
            else if (Register(m2d, owner, image, out error) != null)
            {
                return;
            }
            ReportOnce(assemblyName, "dir|" + dirname, $"{Tag} Picture '{image}' from {assemblyName} is skipped: {error}");
        }

        /// <summary>Called by the <c>NelM2DBase.destruct</c> patch through <see cref="MapRuntime.OnWorldDestructing"/>: releases this world's registrations and textures.</summary>
        internal static void OnWorldDestructing(M2DBase owner)
        {
            if (ReferenceEquals(world, owner)) ReleaseWorld();
        }

        static Registration Register(M2DBase m2d, Assembly owner, string image, out string error)
        {
            if (!CmapImageSource.TryGetModPath(image, out string path, out error)) return null;
            BeginWorld(m2d);
            LoadTable();

            string key = owner.GetName().Name + ":" + path.ToLowerInvariant();
            if (ids.TryGetValue(key, out uint known) && registered.TryGetValue(known, out Registration hit)) return hit;
            if (failed.TryGetValue(key, out string earlier)) return Fail(earlier, out error);

            IResourceLease<Texture2D> lease;
            try
            {
                lease = ResourcesOf(owner).Texture(path);
            }
            catch (Exception ex)
            {
                return Remember(key, "cannot read " + image + " from " + CLAPI.Paths.DefaultResRootOf(owner) + ": " + ex.Message, out error);
            }

            Texture2D texture = lease.Value;
            if (texture.width > CmapImageSource.MaxModImageSize || texture.height > CmapImageSource.MaxModImageSize)
            {
                lease.Dispose();
                return Remember(key, $"the image is {texture.width}x{texture.height} pixels; map images can be at most "
                    + $"{CmapImageSource.MaxModImageSize}x{CmapImageSource.MaxModImageSize}.", out error);
            }

            try
            {
                Registration entry = Create(m2d, IdOf(key), lease);
                registered[entry.Id] = entry;
                return entry;
            }
            catch (Exception ex)
            {
                lease.Dispose();
                return Remember(key, "registering the image failed: " + ex.Message, out error);
            }
        }

        /// <summary>Records images that failed to register in this world, so the same file is not read again.</summary>
        static Registration Remember(string key, string message, out string error)
        {
            failed[key] = message;
            return Fail(message, out error);
        }

        /// <summary>
        /// Builds the PxlCharacter first (all reflection that may break with game versions happens here), then registers it in the image table and atlas source table, so registration never stops halfway.
        /// </summary>
        static Registration Create(M2DBase m2d, uint id, IResourceLease<Texture2D> lease)
        {
            Texture2D texture = lease.Value;
            int width = texture.width;
            int height = texture.height;
            string title = DirectoryPrefix + id.ToString(CultureInfo.InvariantCulture);

            // PxlCharacter → pose (title is the folder name without '/', used by the atlas for lookup) → sequence for direction 0 → frame → layer (named after the image) → PxlImage (texture attached directly).
            var character = new PxlCharacter("CradleLoader_MapImage_" + id.ToString(CultureInfo.InvariantCulture), false);
            var pxlImage = new PxlImage(character) { type = 0, width = width, height = height };
            ImageTextureField().SetValue(pxlImage, texture);
            var pose = new PxlPose(character) { title = title, width = width, height = height };
            var sequence = new PxlSequence(pose, 0) { width = width, height = height };
            pose.ASq[0] = sequence;
            var frame = new PxlFrame(sequence) { name = title };
            var layer = new PxlLayer(frame) { name = ImageName, type = 0 };
            layer.Img = pxlImage;
            frame.ALay = new[] { layer };
            SequenceFramesField().SetValue(sequence, new[] { frame });
            character.createFromOther(new[] { pose }, new Dictionary<PxlImage.PxlImageId, PxlImage> { [pxlImage.idkey] = pxlImage });
            // createFromOther does not change the load state, and the atlas only accepts fully loaded PxlCharacters.
            FieldInfo phase = LoadPhaseField();
            phase.SetValue(character, Enum.ToObject(phase.FieldType, LoadPhaseComplete));

            // Fields set as in vanilla M2ChipImage.readFromBytes; collision cells all 0 (pictures do not collide).
            M2ImageContainer images = m2d.IMGS;
            var chip = new M2ChipImage(images, title + "/", ImageName)
            {
                iwidth = width,
                iheight = height,
                horizony = height / 2,
                chip_id = id,
            };
            chip.setMeta(images.getCImgMeta());
            chip.mesh_type = 1;
            chip.fineWH();
            chip.Aconfig = new byte[chip.clms * chip.rows];
            chip.refineConfig();
            images.FixId(images.assignNewImage(chip));

            // The constructor does ReplaceExternalPng and MTRX.assignMI; releaseMI on world unload. The texture belongs to the Res cache, and MImage does not destroy it.
            var image = new MImage(texture);
            images.Atlas.APxcEntry.Add(new M2ImageAtlas.AtlasPxcEntry(character, title, title, image, null));

            return new Registration { Id = id, Character = character, Image = image, Texture = lease };
        }

        static Registration Fail(string message, out string error)
        {
            error = message;
            return null;
        }

        static string SourceOf(uint id)
        {
            string number = id.ToString(CultureInfo.InvariantCulture);
            return DirectoryPrefix + number + "/" + ImageName + ".png#" + number;
        }

        static bool TryParseDirectory(string dirname, out uint id)
        {
            id = 0;
            if (dirname == null || !dirname.StartsWith(DirectoryPrefix, StringComparison.Ordinal) || !dirname.EndsWith("/", StringComparison.Ordinal))
                return false;
            string number = dirname.Substring(DirectoryPrefix.Length, dirname.Length - DirectoryPrefix.Length - 1);
            return uint.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id >= FirstId;
        }

        /// <summary>Content error: logged once per key (goes into the error record, and is written to the log only once).</summary>
        static void ReportOnce(string owner, string key, string message)
        {
            if (reported.Add(key)) Errors.ErrorLog.ReportContent(owner, message);
        }

        /// <summary>Loader's own problem (the author cannot fix it): logged once per key, not added to the error record.</summary>
        static void LogOnce(string key, string message)
        {
            if (reported.Add(key)) Plugin.Logger.LogError(message);
        }

        static string OwnerNameOf(Assembly assembly)
            => assembly == null ? null : Loader.ModulesAPI.ModNameOf(assembly) ?? assembly.GetName().Name;

        static ModResources ResourcesOf(Assembly owner)
        {
            if (!resources.TryGetValue(owner, out ModResources result))
            {
                // A separate namespace, kept apart from the mod's own CLAPI.Res.For(...) mounts.
                result = CLAPI.Res.For(owner.GetName().Name + "#map").Mount(CLAPI.Paths.DefaultResRootOf(owner));
                resources[owner] = result;
            }
            return result;
        }

        // ================== World ==================

        static void BeginWorld(M2DBase m2d)
        {
            if (ReferenceEquals(world, m2d)) return;
            ReleaseWorld();
            world = m2d;
        }

        static void ReleaseWorld()
        {
            foreach (Registration entry in registered.Values)
            {
                try
                {
                    MTRX.releaseMI(entry.Character);
                }
                catch (Exception ex)
                {
                    Plugin.Logger.LogWarning($"{Tag} Releasing map image {entry.Id} failed: {ex.Message}");
                }
                entry.Texture.Dispose();
            }
            registered.Clear();
            failed.Clear();
            world = null;
        }

        // ================== id table ==================

        static void LoadTable()
        {
            if (ids != null) return;
            ids = new Dictionary<string, uint>(StringComparer.Ordinal);
            keys = new Dictionary<uint, string>();

            string path = TablePath;
            if (!File.Exists(path)) return;
            foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;

                int separator = line.LastIndexOf('=');
                string key = separator > 0 ? line.Substring(0, separator).Trim() : "";
                if (key.IndexOf(':') <= 0
                    || !uint.TryParse(line.Substring(separator + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out uint id)
                    || id < FirstId)
                {
                    Plugin.Logger.LogWarning($"{Tag} Skipping a malformed line in {path}: {line}");
                    continue;
                }
                if (ids.ContainsKey(key) || keys.ContainsKey(id))
                {
                    Plugin.Logger.LogWarning($"{Tag} '{line}' repeats a key or id in {path}; keeping the first.");
                    continue;
                }

                ids[key] = id;
                keys[id] = key;
                nextId = Math.Max(nextId, id + 1);
            }
        }

        static uint IdOf(string key)
        {
            LoadTable();
            if (ids.TryGetValue(key, out uint id)) return id;

            id = nextId++;
            ids[key] = id;
            keys[id] = key;
            SaveTable();
            return id;
        }

        static void SaveTable()
        {
            string path = TablePath;
            try
            {
                var text = new StringBuilder();
                text.Append("# CradleLoader: map image (mod assembly:Res path) -> image id used in TMAP files.\r\n");
                text.Append("# Map files store the ids, so this list is append-only: a key keeps its id forever. Do not edit.\r\n");
                foreach (KeyValuePair<string, uint> pair in ids.OrderBy(p => p.Value))
                {
                    text.Append(pair.Key).Append('=').Append(pair.Value.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                }

                // Write a temporary file first and swap it in: if it crashes halfway, the old file stays intact.
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                File.WriteAllText(temp, text.ToString(), new UTF8Encoding(false));
                if (File.Exists(path))
                    File.Replace(temp, path, null);
                else
                    File.Move(temp, path);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, $"saving the map image id table to {path}");
            }
        }

        // ================== Reflection ==================

        static FieldInfo ImageTextureField() => imageTextureField ??= RequireField(typeof(PxlImage), "I");

        static FieldInfo SequenceFramesField() => sequenceFramesField ??= RequireField(typeof(PxlSequence), "AFrm");

        static FieldInfo LoadPhaseField()
        {
            if (loadPhaseField != null) return loadPhaseField;
            FieldInfo field = RequireField(typeof(PxlCharacter), "load_phase");
            if (!field.FieldType.IsEnum || Enum.GetName(field.FieldType, Enum.ToObject(field.FieldType, LoadPhaseComplete)) != "COMPLETE")
                throw new InvalidOperationException("PxlCharacter.load_phase has no COMPLETE = " + LoadPhaseComplete + " in this game version.");
            return loadPhaseField = field;
        }

        static FieldInfo RequireField(Type type, string name)
            => type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
               ?? throw new InvalidOperationException(type.Name + "." + name + " was not found in this game version.");
    }
}
