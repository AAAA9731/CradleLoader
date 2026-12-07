using System;
using System.Collections.Generic;
using System.IO;
using PixelLiner;
using CradleLoader.Res.Import;
using CradleLoader.Res.Pxls;
using UnityEngine;

namespace CradleLoader.Res.Loaders
{
    /// <summary>
    /// State driver for a composite PXLS load; one instance per <c>ModResources.Pxls(...)</c> call, and <see cref="Runtime.PxlsPump"/> calls <see cref="Tick"/> every frame.
    /// Only waiting for <c>PxlCharacter</c> parsing spans frames; once parsing is done the remaining steps (build textures, bind, register frame names) run synchronously.
    /// </summary>
    internal sealed class PxlsLoadOperation
    {
        private readonly PxlsCharacterHandle handle;
        private readonly PxlCharacter character;
        private readonly string absolutePxlsPath;
        private readonly string mountRoot;
        private readonly string title;
        private readonly FrameNamePolicy framePolicy;
        private readonly string framePrefix;

        private List<FrameWrite> registeredFrameKeys;
        private Texture2D[] ownedTextures;
        private XX.MImage image;
        private bool teardownRequested;
        private bool succeeded;

        internal bool IsDone { get; private set; }

        /// <summary>
        /// Whether this operation currently holds <paramref name="candidateTitle"/>: release was requested but parsing has not finished, so it is not torn down yet.
        /// Meanwhile the title is still in <c>PxlsLoader</c>'s global dictionary, so reloading the same path fails and needs a different title.
        /// </summary>
        internal bool IsPendingTeardownOf(string candidateTitle) => teardownRequested && !IsDone && title == candidateTitle;

        internal PxlsLoadOperation(
            PxlsCharacterHandle handle,
            PxlCharacter character,
            string absolutePxlsPath,
            string mountRoot,
            string title,
            FrameNamePolicy framePolicy,
            string framePrefix)
        {
            this.handle = handle;
            this.character = character;
            this.absolutePxlsPath = absolutePxlsPath;
            this.mountRoot = mountRoot;
            this.title = title;
            this.framePolicy = framePolicy;
            this.framePrefix = framePrefix;
        }

        internal void Tick()
        {
            if (IsDone)
            {
                return;
            }

            if (character.errorOccured())
            {
                Fail(new ResourceLoadException(handle.Id, $"{title} failed to parse: {character.error_str}"));
                return;
            }

            if (!character.isLoadCompleted())
            {
                return;
            }

            if (teardownRequested)
            {
                // The lease was released before parsing finished; the coroutine cannot be cancelled cleanly, so let it finish. No external state is bound yet, so just free the title slot.
                PxlsLoader.disposeCharacter(title, dispose_image: true);
                IsDone = true;
                return;
            }

            Finish();
        }

        /// <summary>Called by <c>ResourceCache</c> when the reference count reaches zero. If parsing is not finished, only marks it for the next <see cref="Tick"/>; if already Ready, cleans up in order right away so stale data does not pollute the game's shared global state.</summary>
        internal void RequestDispose()
        {
            if (!IsDone)
            {
                teardownRequested = true;
                return;
            }

            if (succeeded)
            {
                TeardownReady();
            }
            // Failed loads were already disposeCharacter'd in Fail().
        }

        private void Finish()
        {
            try
            {
                int externalCount = character.getExternalTextureArray()?.Length ?? 0;

                if (externalCount > 0)
                {
                    LoadExternalTextures(externalCount);

                    // Must use ReplaceExternalPng, not AddExternalPng: Add appends, doubling the placeholder slots and rendering the atlas fully transparent.
                    character.ReplaceExternalPng(ownedTextures, _do_not_destruct: true);
                    image = new XX.MImage(ownedTextures[0]) { dispose_texture = false };
                }
                else
                {
                    Texture embedded = FirstEmbeddedTexture(character);
                    if (embedded == null)
                    {
                        throw new ResourceLoadException(
                            handle.Id, $"{title} has neither external textures nor an embedded image; the PXLS file may be corrupt.");
                    }

                    image = new XX.MImage(embedded) { dispose_texture = false };
                }

                // assignMI must come after ReplaceExternalPng; frame name registration must come after assignMI, otherwise it hits the empty-texture trap in MTRX.getMI.
                XX.MTRX.assignMI(character, image);
                registeredFrameKeys = PxlsRegistration.Register(character, framePolicy, framePrefix);
                if (framePolicy == FrameNamePolicy.Raw)
                {
                    PxlsRegistration.WarnIfOverwritten(registeredFrameKeys, handle.Id);
                }

                XX.MImage roundTrip = XX.MTRX.getMI(character, no_make_mi: true);
                if (!ReferenceEquals(roundTrip, image))
                {
                    Plugin.Logger.LogError(
                        $"[CradleLoader.Res] assignMI check failed for {title}: getMI(no_make_mi:true) did not return the MImage that was just bound. " +
                        "There may be an ordering regression -- check the call order in PxlsLoadOperation.Finish.");
                }

                succeeded = true;
                IsDone = true;
                handle.MarkReady(character, image, externalCount);
            }
            catch (Exception ex)
            {
                // A failure partway through Finish may have built some textures/bindings already; clean them up fully to avoid leftovers or leaks.
                CleanupPartialFinish();
                Fail(ex as ResourceLoadException ?? new ResourceLoadException(handle.Id, $"{title} failed during the finish stage: {ex.Message}", ex));
            }
        }

        /// <summary>Resolves and decodes each external texture into <see cref="ownedTextures"/>; if it throws partway, the ones already built are destroyed by <see cref="CleanupPartialFinish"/>.</summary>
        private void LoadExternalTextures(int count)
        {
            ownedTextures = new Texture2D[count];

            for (int i = 0; i < count; i++)
            {
                string path = PxlsNaming.ResolveExternalTexturePath(absolutePxlsPath, i, title);
                if (path == null)
                {
                    throw new ResourceLoadException(
                        handle.Id, $"{title} is missing external texture #{i} (none of the three candidate file names were found; see PxlsNaming).");
                }

                byte[] bytes;
                try
                {
                    bytes = File.ReadAllBytes(path);
                }
                catch (Exception ex)
                {
                    throw new ResourceLoadException(handle.Id, $"Failed to read external texture #{i} of {title}: {path}", ex);
                }

                // External textures are imported with _import.json too.
                ResourceId textureId = new ResourceId(handle.Id.ModId, ResourceKind.Texture, handle.Id.Path + ".texture" + i);
                TextureImportSettings textureSettings = ImportMetaResolver.ResolveTexture(mountRoot, path);
                ownedTextures[i] = TextureLoader.FromBytes(bytes, textureId, textureSettings);
            }
        }

        private static Texture FirstEmbeddedTexture(PxlCharacter character)
        {
            Dictionary<PxlImage.PxlImageId, PxlImage> images = character.getImageObject();
            if (images == null)
            {
                return null;
            }

            foreach (KeyValuePair<PxlImage.PxlImageId, PxlImage> entry in images)
            {
                return entry.Value.get_I();
            }

            return null;
        }

        private void Fail(ResourceLoadException error)
        {
            PxlsLoader.disposeCharacter(title, dispose_image: true);
            IsDone = true;
            handle.MarkFaulted(error);
        }

        private void CleanupPartialFinish()
        {
            if (registeredFrameKeys != null)
            {
                PxlsRegistration.Unregister(registeredFrameKeys);
                registeredFrameKeys = null;
            }

            if (image != null)
            {
                XX.MTRX.releaseMI(character, disposing: false, dispose_mti: false);
                image.DisposeMaterial();
                image.Dispose();
                image = null;
            }

            DestroyOwnedTextures();
        }

        private void TeardownReady()
        {
            PxlsRegistration.Unregister(registeredFrameKeys);
            // disposing:false avoids destroying the cached Material that consumers still reference; the MImage is released by this code right after. dispose_mti is always false because it releases nothing.
            XX.MTRX.releaseMI(character, disposing: false, dispose_mti: false);
            image.DisposeMaterial();
            image.Dispose();
            // dispose_image:true is safe: external slots have do_not_destruct==true, so PxlCharacter.Destroy only clears the slots and this code destroys the textures itself.
            PxlsLoader.disposeCharacter(title, dispose_image: true);
            DestroyOwnedTextures();
        }

        private void DestroyOwnedTextures()
        {
            if (ownedTextures == null)
            {
                return;
            }

            foreach (Texture2D texture in ownedTextures)
            {
                if (texture != null)
                {
                    UnityEngine.Object.DestroyImmediate(texture);
                }
            }

            ownedTextures = null;
        }
    }
}
