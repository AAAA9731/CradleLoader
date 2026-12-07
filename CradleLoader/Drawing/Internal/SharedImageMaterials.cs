using System.Collections.Generic;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// Materials shared by image slots: one <c>MTRX.newMtr(MTRX.blend2ShaderImg(BLEND.NORMAL))</c> per texture with <c>_MainTex</c> set,
    /// lifetime managed by reference counting. Image slots only set the texture and write no other material properties (color and alpha go through vertex colors), so sharing is safe.
    /// Main thread only; callers must pair <see cref="Acquire"/> with <see cref="Release"/>.
    /// </summary>
    internal static class SharedImageMaterials
    {
        sealed class Entry
        {
            internal Material Material;
            internal int RefCount;
        }

        static readonly Dictionary<Texture, Entry> entries = new();

        /// <summary>Gets the shared material for a texture and increments its reference count; repeated calls for the same texture return the same material. <paramref name="texture"/> must not be null (guaranteed by the <c>DrawImage</c> constructor).</summary>
        internal static Material Acquire(Texture texture)
        {
            if (!entries.TryGetValue(texture, out Entry entry))
            {
                Material material = MTRX.newMtr(MTRX.blend2ShaderImg(BLEND.NORMAL));
                material.SetTexture("_MainTex", texture);
                entry = new Entry { Material = material };
                entries[texture] = entry;
            }

            entry.RefCount++;
            return entry.Material;
        }

        /// <summary>Decrements the reference count; at 0 destroys the material and removes it from the table. Does nothing for null (slot holds no texture yet).</summary>
        internal static void Release(Texture texture)
        {
            if (texture is null || !entries.TryGetValue(texture, out Entry entry))
            {
                return;
            }

            if (--entry.RefCount > 0)
            {
                return;
            }

            entries.Remove(texture);
            if (entry.Material != null)
            {
                UnityEngine.Object.Destroy(entry.Material);
            }
        }
    }
}
