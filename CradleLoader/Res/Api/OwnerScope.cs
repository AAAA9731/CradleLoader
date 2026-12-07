using System;
using System.Collections.Generic;
using CradleLoader.Res.Import;
using CradleLoader.Res.Pxls;
using UnityEngine;

namespace CradleLoader.Res
{
    /// <summary>
    /// Load-and-keep entry point: deduplicated by path, no manual Dispose; lifetime tied to the owning <see cref="ModResources"/>; <see cref="ReleaseAll"/> releases everything.
    /// Behavior on not-found/load failure is controlled by <see cref="Settings.CLSettings.ResStrictMode"/>: on, it throws; off, it logs an error and returns a placeholder object (usage errors such as bad arguments still throw).
    /// </summary>
    public sealed class OwnerScope
    {
        /// <summary>Name shared by the placeholder texture and placeholder audio; the icon atlas uses it to recognize the placeholder texture and treat it as "not loaded" rather than a real icon.</summary>
        internal const string PlaceholderName = "CLRes_Placeholder";

        private readonly ModResources owner;
        private readonly Dictionary<ResourceId, (object Value, IDisposable Cleanup)> held =
            new Dictionary<ResourceId, (object, IDisposable)>();

        internal OwnerScope(ModResources owner)
        {
            this.owner = owner;
        }

        /// <summary>Gets raw bytes; <paramref name="path"/> must include its extension.</summary>
        public byte[] Bytes(string path) => Get(
            new ResourceId(owner.ModId, ResourceKind.Bytes, path),
            () => owner.Bytes(path),
            () => (Array.Empty<byte>(), (IDisposable)null));

        /// <summary>Gets a <c>.png</c>/<c>.jpg</c> as a <see cref="Texture2D"/>; same rules as <see cref="ModResources.Texture"/>.</summary>
        public Texture2D Texture(string path) => Get(
            new ResourceId(owner.ModId, ResourceKind.Texture, path),
            () => owner.Texture(path),
            CreatePlaceholderTexture);

        /// <summary>Gets an image wrapped as <c>XX.MImage</c>; same rules as <see cref="ModResources.Image"/>.</summary>
        public XX.MImage Image(string path) => Get(
            new ResourceId(owner.ModId, ResourceKind.Image, path),
            () => owner.Image(path),
            CreatePlaceholderImage);

        /// <summary>The placeholder for not-found/decode failure is a very short silent <see cref="AudioClip"/>.</summary>
        public AudioClip Audio(string path) => Get(
            new ResourceId(owner.ModId, ResourceKind.Audio, path),
            () => owner.Audio(path),
            CreatePlaceholderAudio);

        /// <summary>The placeholder when not found is a <see cref="VideoHandle"/> whose <see cref="VideoHandle.AbsolutePath"/> is <c>null</c>.</summary>
        public VideoHandle Video(string path) => Get(
            new ResourceId(owner.ModId, ResourceKind.Video, path),
            () => owner.Video(path),
            () => (new VideoHandle(null), (IDisposable)null));

        /// <summary>On file not found/read failure returns a placeholder handle that is immediately <c>Faulted</c> (PXLS has no placeholder character, unlike the placeholder texture of <see cref="Texture"/>/<see cref="Image"/>).</summary>
        public PxlsCharacterHandle Pxls(string path, PxlsImportSettings over = null)
        {
            ResourceId id = new ResourceId(owner.ModId, ResourceKind.Pxls, path);
            return Get(
                id,
                () => owner.Pxls(path, over),
                () =>
                {
                    PxlsCharacterHandle handle = new PxlsCharacterHandle(id, "<placeholder>", FrameNamePolicy.None, "");
                    handle.MarkFaulted(new ResourceLoadException(id, "PXLS load failed; a placeholder (Faulted) handle is used instead."));
                    return (handle, (IDisposable)null);
                });
        }

        private T Get<T>(ResourceId id, Func<IResourceLease<T>> acquire, Func<(T Value, IDisposable Cleanup)> placeholder)
        {
            if (held.TryGetValue(id, out (object Value, IDisposable Cleanup) existing))
            {
                return (T)existing.Value;
            }

            try
            {
                IResourceLease<T> lease = acquire();
                T value = lease.Value;
                held[id] = (value, lease);
                return value;
            }
            catch (Exception ex) when (!Settings.CLSettings.ResStrictMode
                && (ex is ResourceNotFoundException || ex is ResourceLoadException))
            {
                Errors.ErrorLog.ReportContent(owner.ModId, $"[CradleLoader.Res] {id} failed to load; using a placeholder object instead: {ex.Message}");
                (T value, IDisposable cleanup) = placeholder();
                held[id] = (value, cleanup);
                return value;
            }
        }

        /// <summary>Releases every resource held by this scope.</summary>
        public void ReleaseAll()
        {
            foreach ((object _, IDisposable cleanup) in held.Values)
            {
                cleanup?.Dispose();
            }

            held.Clear();
        }

        private static (Texture2D Value, IDisposable Cleanup) CreatePlaceholderTexture()
        {
            Texture2D texture = new Texture2D(4, 4, TextureFormat.ARGB32, mipChain: false, linear: false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = PlaceholderName,
            };

            Color32 magenta = new Color32(255, 0, 255, 255);
            Color32[] pixels = new Color32[texture.width * texture.height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = magenta;
            }

            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            return (texture, new DisposeAction(() => UnityEngine.Object.DestroyImmediate(texture)));
        }

        private static (XX.MImage Value, IDisposable Cleanup) CreatePlaceholderImage()
        {
            (Texture2D texture, IDisposable textureCleanup) = CreatePlaceholderTexture();
            XX.MImage image = new XX.MImage(texture) { dispose_texture = false };

            void Unload()
            {
                image.DisposeMaterial();
                image.Dispose();
                textureCleanup.Dispose();
            }

            return (image, new DisposeAction(Unload));
        }

        private static (AudioClip Value, IDisposable Cleanup) CreatePlaceholderAudio()
        {
            AudioClip clip = AudioClip.Create(PlaceholderName, 1, 1, 44100, stream: false);
            clip.SetData(new float[1], 0);
            return (clip, new DisposeAction(() => UnityEngine.Object.DestroyImmediate(clip)));
        }

        private sealed class DisposeAction : IDisposable
        {
            private readonly Action action;

            internal DisposeAction(Action action)
            {
                this.action = action;
            }

            public void Dispose() => action?.Invoke();
        }
    }
}
