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
    /// .cmap 里的模组图片：picture 的 <c>image="res:相对路径"</c>，路径相对模组的 Res 目录（模组包的 <c>Res/</c>）。
    /// <para>
    /// 每张图在原版图片表里占一个固定 id（从 <see cref="FirstId"/> 起），记在 StateDir 的 <c>map-images.txt</c>，只增不改，
    /// 所以写进 TMAP 的 id 跨会话不变。一张图一个目录 <c>cl_img_&lt;id&gt;/</c>，图名 <c>image</c>。
    /// </para>
    /// <para>
    /// 每个世界（M2DBase）第一次用到时登记：纹理 → 只含这张图的 PxlCharacter（加进芯片图集的来源表）→ M2ChipImage（mesh_type 1，Meta 为空）。
    /// 原版读到地图的 IMGDIR 时把目录加进图集，之后按原版流程把图画进图集、给 M2ChipImage 建网格。世界卸载时放掉。
    /// </para>
    /// 只在主线程使用。
    /// </summary>
    internal static class MapCustomImages
    {
        const string Tag = "[CradleLoader.Map]";

        /// <summary>
        /// 第一个 id。原版图片 id 不到 12000（0.30i 最大 11054）；原版运行时新分配的 id 从已有最大值往上数，碰不到这里。
        /// 不调 <c>reserveId</c>：抬高 chips_id_max 会让原版后面新分配的 id 落到这个区间里来。
        /// </summary>
        internal const uint FirstId = 65536;

        const string DirectoryPrefix = "cl_img_";
        const string ImageName = "image";
        const string TableFileName = "map-images.txt";

        /// <summary>PxlCharacter 私有枚举 LP 的 COMPLETE。</summary>
        const int LoadPhaseComplete = 128;

        sealed class Registration
        {
            internal uint Id;
            internal PxlCharacter Character;
            internal MImage Image;
            internal IResourceLease<Texture2D> Texture;
        }

        // 持久 id 表：key 是"程序集名:小写路径"。
        static Dictionary<string, uint> ids;
        static Dictionary<uint, string> keys;
        static uint nextId = FirstId;

        // 当前世界登记过的图，和登记失败的（key → 原因，本世界不再重试）。
        static M2DBase world;
        static readonly Dictionary<uint, Registration> registered = new();
        static readonly Dictionary<string, string> failed = new(StringComparer.Ordinal);

        static readonly Dictionary<Assembly, ModResources> resources = new();

        // 报过的错误，同一条每个会话只报一次。
        static readonly HashSet<string> reported = new(StringComparer.Ordinal);

        // PixelLiner 不在 publicize 范围内，私有字段用反射取。
        static FieldInfo imageTextureField;
        static FieldInfo sequenceFramesField;
        static FieldInfo loadPhaseField;

        static string TablePath => Path.Combine(CLAPI.Paths.StateDir, TableFileName);

        /// <summary>
        /// 把 <paramref name="document"/>（编译用的副本）里的模组图片换成登记后的原版写法 <c>cl_img_&lt;id&gt;/image.png#&lt;id&gt;</c>。
        /// 登记不了的（文件缺、读不了、太大）记一条错误并从副本里删掉这个元素，地图照常编译。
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
        /// 原版准备图集目录前调用（补丁）。<paramref name="dirname"/> 是模组图片的目录、本世界还没登记时，按 id 表找回程序集和路径登记。
        /// 以前的会话写到磁盘上的 TMAP（<c>LoadAndEnterCmap</c> 装过的图）也引用这些 id，进这种图时走这里。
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

        /// <summary>由 <c>NelM2DBase.destruct</c> 的补丁经 <see cref="MapRuntime.OnWorldDestructing"/> 调用：放掉这个世界的登记和纹理。</summary>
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

        /// <summary>记下这个世界里登记失败的图，同一张图不再重复读文件。</summary>
        static Registration Remember(string key, string message, out string error)
        {
            failed[key] = message;
            return Fail(message, out error);
        }

        /// <summary>
        /// 先搭 PxlCharacter（会因游戏版本变化而失败的反射都在这一步），再登记进图片表和图集来源表，避免登记到一半。
        /// </summary>
        static Registration Create(M2DBase m2d, uint id, IResourceLease<Texture2D> lease)
        {
            Texture2D texture = lease.Value;
            int width = texture.width;
            int height = texture.height;
            string title = DirectoryPrefix + id.ToString(CultureInfo.InvariantCulture);

            // PxlCharacter → pose（标题是目录名去掉 '/'，图集按它找）→ 朝向 0 的 sequence → frame → layer（名字是图名）→ PxlImage（直接挂纹理）。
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
            // createFromOther 不改加载状态，图集只认加载完成的 PxlCharacter。
            FieldInfo phase = LoadPhaseField();
            phase.SetValue(character, Enum.ToObject(phase.FieldType, LoadPhaseComplete));

            // 字段照原版 M2ChipImage.readFromBytes 设；碰撞格全 0（picture 不参与碰撞）。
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

            // 构造时 ReplaceExternalPng 并 MTRX.assignMI；世界卸载时 releaseMI。纹理归 Res 缓存，MImage 不销毁它。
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

        /// <summary>内容错误：同一个 key 只记一次（进错误记录，日志里也只写一次）。</summary>
        static void ReportOnce(string owner, string key, string message)
        {
            if (reported.Add(key)) Errors.ErrorLog.ReportContent(owner, message);
        }

        /// <summary>加载器自己的问题（作者改不了）：同一个 key 只写一次日志，不进错误记录。</summary>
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
                // 单独的命名空间，不和模组自己 CLAPI.Res.For(...) 的挂载混在一起。
                result = CLAPI.Res.For(owner.GetName().Name + "#map").Mount(CLAPI.Paths.DefaultResRootOf(owner));
                resources[owner] = result;
            }
            return result;
        }

        // ================== 世界 ==================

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

        // ================== id 表 ==================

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

                // 先写临时文件再换过去：写到一半崩溃时旧文件还完整。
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

        // ================== 反射 ==================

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
