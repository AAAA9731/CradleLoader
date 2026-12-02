using System.Collections.Generic;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// 图片槽共用的材质：同一张贴图只建一份 <c>MTRX.newMtr(MTRX.blend2ShaderImg(BLEND.NORMAL))</c> 并设置 <c>_MainTex</c>，
    /// 按引用计数管理生命周期。图片槽只设置贴图、不对材质写其他属性（颜色、透明度都走顶点色），所以可以安全共享。
    /// 只在主线程使用；调用方要成对使用 <see cref="Acquire"/> 与 <see cref="Release"/>。
    /// </summary>
    internal static class SharedImageMaterials
    {
        sealed class Entry
        {
            internal Material Material;
            internal int RefCount;
        }

        static readonly Dictionary<Texture, Entry> entries = new();

        /// <summary>取得贴图对应的共享材质并把引用计数 +1；同一张贴图反复调用返回同一个材质。<paramref name="texture"/> 不能为 null（<c>DrawImage</c> 构造时已保证）。</summary>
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

        /// <summary>引用计数 -1；减到 0 时销毁材质并移出表。传入 null（槽还没持有任何贴图）时无操作。</summary>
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
