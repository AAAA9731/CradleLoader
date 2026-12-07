using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using PixelLiner;
using CradleLoader.Res.Core;
using CradleLoader.Res.Import;
using CradleLoader.Res.Loaders;
using CradleLoader.Res.Mounts;
using CradleLoader.Res.Pxls;
using CradleLoader.Res.Runtime;
using UnityEngine;

namespace CradleLoader.Res
{
    /// <summary>A mod's resource handle: mounts folders and loads resources. Get it from <see cref="ResAPI.For"/>; there is one instance per <c>modId</c>.</summary>
    public sealed class ModResources
    {
        private readonly MountTable mountTable = new MountTable();

        /// <summary>The mod id passed to <see cref="ResAPI.For"/>; also the <see cref="ResourceId.ModId"/> of resources loaded here.</summary>
        public string ModId { get; }

        /// <summary>Load-and-keep entry point; see <see cref="OwnerScope"/>.</summary>
        public OwnerScope Own { get; }

        internal ModResources(string modId)
        {
            ModId = modId;
            Own = new OwnerScope(this);
        }

        // Mounting

        /// <summary>
        /// Mounts the conventional <see cref="Infra.PathsAPI.DefaultResRootOf"/>: the package's <c>Res/</c> for a mod package, or the subfolder named after the DLL next to the DLL for a plain BepInEx plugin. Must be called directly from the mod's own code, not through a wrapper, otherwise <see cref="Assembly.GetCallingAssembly"/> returns the wrapper's folder.
        /// </summary>
        /// <remarks><see cref="MethodImplOptions.NoInlining"/> keeps the method from being inlined, which would make <c>GetCallingAssembly</c> see the wrong frame.</remarks>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public ModResources MountDefault(int priority = 0)
        {
            return Mount(CLAPI.Paths.DefaultResRootOf(Assembly.GetCallingAssembly()), priority);
        }

        /// <summary>Mounts any absolute path; during development it can point at the source folder with a higher priority to override the release folder.</summary>
        public ModResources Mount(string absoluteRoot, int priority = 0)
        {
            if (string.IsNullOrEmpty(absoluteRoot))
            {
                throw new ArgumentException("absoluteRoot cannot be empty.", nameof(absoluteRoot));
            }

            mountTable.Add(absoluteRoot, priority);
            return this;
        }

        /// <summary>Snapshot of the current mounts in probe order: higher priority first; on ties, later mounts first.</summary>
        public IReadOnlyList<MountInfo> Mounts
        {
            get
            {
                List<MountInfo> result = new List<MountInfo>(mountTable.Mounts.Count);
                foreach (DirectoryMount mount in mountTable.Mounts)
                {
                    result.Add(new MountInfo(mount.RootPath, mount.Priority));
                }

                return result;
            }
        }

        /// <summary>Probes the file for <paramref name="id"/> by mount order and extension without loading it; returns <c>true</c> with the absolute path when found.</summary>
        public bool TryResolve(ResourceId id, out string absolutePath) =>
            mountTable.TryResolve(id, out absolutePath, out _);

        // Loading

        /// <summary>Reads raw bytes. <paramref name="path"/> must include its extension (no extension probing).</summary>
        public IResourceLease<byte[]> Bytes(string path)
        {
            ResourceId id = new ResourceId(ModId, ResourceKind.Bytes, path);
            return ResourceCache.AcquireSync<byte[]>(id, () => (LoadBytes(id), null));
        }

        /// <summary>Reads a <c>.png</c>/<c>.jpg</c> as a bare <see cref="Texture2D"/>; import settings come from sidecar JSON metadata (each folder's <c>_import.json</c> layered, then the file's own <c>.import.json</c>); see <see cref="ImportMetaResolver.ResolveTexture"/>.</summary>
        public IResourceLease<Texture2D> Texture(string path)
        {
            ResourceId id = new ResourceId(ModId, ResourceKind.Texture, path);
            return ResourceCache.AcquireSync<Texture2D>(id, () =>
            {
                byte[] bytes = LoadBytes(id, out string absolutePath, out string mountRoot);
                TextureImportSettings settings = ImportMetaResolver.ResolveTexture(mountRoot, absolutePath);
                Texture2D texture = TextureLoader.FromBytes(bytes, id, settings);
                return (texture, (Action)(() => UnityEngine.Object.DestroyImmediate(texture)));
            });
        }

        /// <summary>
        /// Reads an image and wraps it as an <see cref="XX.MImage"/> the game can use directly (material/shader cache).
        /// Reuses the <see cref="Texture"/> cache (holds an internal <c>Texture</c> lease), so the underlying texture is read and decoded only once.
        /// </summary>
        public IResourceLease<XX.MImage> Image(string path)
        {
            ResourceId id = new ResourceId(ModId, ResourceKind.Image, path);
            return ResourceCache.AcquireSync<XX.MImage>(id, () =>
            {
                IResourceLease<Texture2D> textureLease = Texture(path);
                XX.MImage image;
                try
                {
                    image = new XX.MImage(textureLease.Value)
                    {
                        // The texture belongs to the underlying Texture cache entry; MImage.Dispose() must not destroy it again.
                        dispose_texture = false,
                    };
                }
                catch
                {
                    textureLease.Dispose();
                    throw;
                }

                void Unload()
                {
                    image.DisposeMaterial();
                    image.Dispose();
                    textureLease.Dispose();
                }

                return (image, (Action)Unload);
            });
        }

        /// <summary>
        /// Reads a PixelLiner character (<c>.pxls</c>/<c>.pxl</c>). Parsing spans frames, so it returns a <see cref="PxlsCharacterHandle"/> immediately; subscribe to its <c>Ready</c>/<c>Faulted</c> events for the result.
        /// Must be called after <see cref="CLAPI.Game.Assets.IsReady"/>, otherwise throws <see cref="InvalidOperationException"/> (regardless of strict mode).
        /// </summary>
        public IResourceLease<PxlsCharacterHandle> Pxls(string path, PxlsImportSettings over = null)
        {
            ResourceId id = new ResourceId(ModId, ResourceKind.Pxls, path);
            return ResourceCache.AcquireSync<PxlsCharacterHandle>(id, () =>
            {
                if (!API.GameSessionRuntime.IsReady)
                {
                    throw new InvalidOperationException(
                        $"[CradleLoader.Res] {id} loaded too early: PXLS must be loaded after the game is ready. " +
                        "Wrap the call in CLAPI.Game.Assets.WhenReady(...).");
                }

                byte[] bytes = LoadBytes(id, out string absolutePath, out string mountRoot);
                PxlsImportSettings settings = ImportMetaResolver.ResolvePxls(mountRoot, absolutePath, over);
                string baseTitle = PxlsNaming.BuildTitle(ModId, id.Path);
                string title = baseTitle;
                // The default prefix must include the resource's own path, not just modId, otherwise same-named poses (idle/walk) collide between characters.
                string prefix = settings.FrameNamePrefix ?? (ModId + "/" + id.Path + "/");

                PxlCharacter character = PxlsLoader.loadCharacterASync(title, bytes, null, settings.PixelsPerUnit, settings.AutoFlipX);
                // An old load released before parsing finished keeps its title until background parsing ends; in that case retry with a generation suffix so a release-then-reacquire does not fail.
                // Retry only when the title really is held by such a pending-teardown load; a real leak (no such load) still throws.
                for (int generation = 2;
                     character == null && generation <= PxlsNaming.MaxTitleGenerations && PxlsPump.IsTitlePendingTeardown(title);
                     generation++)
                {
                    title = PxlsNaming.BuildTitleGeneration(baseTitle, generation);
                    character = PxlsLoader.loadCharacterASync(title, bytes, null, settings.PixelsPerUnit, settings.AutoFlipX);
                }

                if (character == null)
                {
                    throw new ResourceLoadException(
                        id, $"PXLS load failed: title \"{title}\" already exists (a previous load of the same path may not have been released properly).");
                }

                // Must be true, otherwise parsing tries Resources.Load with external_png_header and the exception is swallowed into an ERROR.
                character.no_load_external_texture_on_first = true;

                PxlsCharacterHandle handle = new PxlsCharacterHandle(id, title, settings.FrameNamePolicy, prefix);
                PxlsLoadOperation operation = new PxlsLoadOperation(
                    handle, character, absolutePath, mountRoot, title, settings.FrameNamePolicy, prefix);
                PxlsPump.Enqueue(operation);

                return (handle, (Action)operation.RequestDispose);
            });
        }

        /// <summary>Reads a <c>.wav</c>/<c>.ogg</c> as a native Unity <see cref="AudioClip"/>; playback is up to the caller's <c>AudioSource</c>. See <see cref="Loaders.AudioLoader"/>.</summary>
        public IResourceLease<AudioClip> Audio(string path)
        {
            ResourceId id = new ResourceId(ModId, ResourceKind.Audio, path);
            return ResourceCache.AcquireSync<AudioClip>(id, () =>
            {
                byte[] bytes = LoadBytes(id, out string absolutePath, out _);
                AudioClip clip = AudioLoader.FromBytes(bytes, absolutePath, id);
                return (clip, (Action)(() => UnityEngine.Object.DestroyImmediate(clip)));
            });
        }

        /// <summary>Resolves the absolute path of an <c>.mp4</c> and wraps it in a <see cref="VideoHandle"/>; only the path is resolved, nothing is read. The caller plays it from disk with its own <c>VideoPlayer</c>.</summary>
        public IResourceLease<VideoHandle> Video(string path)
        {
            ResourceId id = new ResourceId(ModId, ResourceKind.Video, path);
            return ResourceCache.AcquireSync<VideoHandle>(id, () =>
            {
                if (!mountTable.TryResolve(id, out string absolutePath, out _, out MountProbeLog probeLog))
                {
                    throw new ResourceNotFoundException(id, probeLog.BuildMessage());
                }

                return (new VideoHandle(absolutePath), (Action)null);
            });
        }

        private byte[] LoadBytes(ResourceId id) => LoadBytes(id, out _, out _);

        /// <summary>Same as above, and also returns the resolved absolute path and the matching mount root, used by <see cref="ImportMetaResolver"/> for the folder chain lookup.</summary>
        private byte[] LoadBytes(ResourceId id, out string absolutePath, out string mountRoot)
        {
            if (!mountTable.TryResolve(id, out absolutePath, out mountRoot, out MountProbeLog probeLog))
            {
                throw new ResourceNotFoundException(id, probeLog.BuildMessage());
            }

            try
            {
                return File.ReadAllBytes(absolutePath);
            }
            catch (Exception ex)
            {
                throw new ResourceLoadException(id, $"Failed to read file: {absolutePath}", ex);
            }
        }

        // [CLResource] static field binding

        /// <summary>Scans every type in the caller's own assembly and fills all static fields marked with <see cref="CLResourceAttribute"/>.</summary>
        /// <returns>Number of fields bound in this call.</returns>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public int BindStaticFields()
        {
            return BindStaticFields(Assembly.GetCallingAssembly());
        }

        /// <summary>Scans every type in the given assembly.</summary>
        /// <returns>Number of fields bound in this call.</returns>
        public int BindStaticFields(Assembly assembly)
        {
            if (assembly == null)
            {
                throw new ArgumentNullException(nameof(assembly));
            }

            int bound = 0;
            foreach (Type type in CLAPI.Types.Of(assembly))
            {
                bound += BindStaticFields(type);
            }

            return bound;
        }

        /// <summary>Scans a single type; use it to narrow the scope or to bind a type from another assembly.</summary>
        /// <returns>Number of fields bound in this call.</returns>
        public int BindStaticFields(Type type)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            int bound = 0;
            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            {
                CLResourceAttribute attr = field.GetCustomAttribute<CLResourceAttribute>();
                if (attr == null)
                {
                    continue;
                }

                if (field.IsInitOnly || field.IsLiteral)
                {
                    Plugin.Logger.LogWarning(
                        $"[CradleLoader.Res] {type.FullName}.{field.Name} is readonly/const and cannot be back-filled; skipped.");
                    continue;
                }

                try
                {
                    BindField(field, attr.Path);
                    bound++;
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"binding {type.FullName}.{field.Name} to resource \"{attr.Path}\"");
                }
            }

            return bound;
        }

        /// <summary>Dispatches to the matching <see cref="Own"/> method by field type. An unsupported type throws; <see cref="BindStaticFields(Type)"/> logs it and binds the other fields as usual.</summary>
        private void BindField(FieldInfo field, string path)
        {
            Type fieldType = field.FieldType;

            if (fieldType == typeof(byte[]))
            {
                field.SetValue(null, Own.Bytes(path));
                return;
            }

            if (fieldType == typeof(Texture2D))
            {
                field.SetValue(null, Own.Texture(path));
                return;
            }

            if (fieldType == typeof(XX.MImage))
            {
                field.SetValue(null, Own.Image(path));
                return;
            }

            if (fieldType == typeof(PxlsCharacterHandle))
            {
                // PXLS can only be parsed once game assets are ready; auto-binding runs before that, so bind after ready.
                API.GameSessionRuntime.WhenReady(() =>
                {
                    try
                    {
                        field.SetValue(null, Own.Pxls(path));
                    }
                    catch (Exception ex)
                    {
                        CLAPI.Errors.Report(ex,
                            $"binding {field.DeclaringType?.FullName}.{field.Name} to PXLS \"{path}\" once the game resources are ready");
                    }
                });
                return;
            }

            if (fieldType == typeof(AudioClip))
            {
                field.SetValue(null, Own.Audio(path));
                return;
            }

            if (fieldType == typeof(VideoHandle))
            {
                field.SetValue(null, Own.Video(path));
                return;
            }

            throw new NotSupportedException(
                $"Field type {fieldType.Name} is not supported for auto-binding yet. Currently supported: byte[] / Texture2D / XX.MImage / " +
                "PxlsCharacterHandle / AudioClip / VideoHandle.");
        }
    }
}
