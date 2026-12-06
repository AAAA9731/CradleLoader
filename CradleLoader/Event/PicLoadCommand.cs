using System;
using System.Collections.Generic;
using System.Reflection;
using Better;
using CradleLoader.Res;
using evt;
using PixelLiner;
using UnityEngine;
using XX;

namespace CradleLoader.Events
{
    /// <summary>
    /// 内置命令 <c>PIC_LOAD &lt;id&gt; &lt;ModId/path&gt; [origin_x origin_y]</c>：把模组素材（<c>ModId/path</c>，经 <c>CLAPI.Res</c> 取图）
    /// 登记为原版图片表里的 <c>&lt;id&gt;</c>，之后用 <c>PIC</c> 系列命令显示。模组需先调用 <c>CLAPI.Res.For("ModId")</c> 挂载素材。
    /// 同一 id 换成另一张图时替换；id 与原版已有的图片重名时拒绝。
    /// </summary>
    internal static class PicLoadCommand
    {
        private sealed class Entry
        {
            internal string ImageId;
            internal EvImg Img;
            // 纹理的引用计数挂在租约上，租约被 GC 终结时会释放；登记项必须握住它，
            // 否则纹理归零会被卸掉，图片变成空的。换图时才放。
            internal IResourceLease<Texture2D> Lease;
            // 原点记在登记项里，同一张图只改原点时才能认出来并重新生成。
            internal float OriginX;
            internal float OriginY;
        }

        private static readonly Dictionary<string, Entry> Loaded = new Dictionary<string, Entry>(StringComparer.Ordinal);

        // PixelLiner 不在 publicize 范围内，这两个私有字段用反射取。
        private static FieldInfo fiPxlImageTexture;
        private static FieldInfo fiPxlSequenceFrames;

        /// <summary>消费一行 PIC_LOAD。预读和运行各调用一次，重复调用同一图片不会重复注册。</summary>
        internal static void Handle(StringHolder r)
        {
            string at = EventLine.At(EventLine.Where(r));
            try
            {
                Load(r, at);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "PIC_LOAD" + at);
            }
        }

        // at 是报错时接在消息后面的位置（EventLine.At），由 Handle 算好。
        private static void Load(StringHolder r, string at)
        {
            string id = r._1;
            string image = r._2;
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(image))
            {
                EventLog.Warn("PIC_LOAD needs: PIC_LOAD <id> <ModId/path> [origin_x origin_y]" + at);
                return;
            }

            int slash = image.IndexOf('/');
            if (slash <= 0 || slash == image.Length - 1)
            {
                EventLog.Warn("PIC_LOAD: image '" + image + "' must look like <ModId>/<path>, e.g. MyMod/pics/x" + at);
                return;
            }

            string modId = image.Substring(0, slash);
            string path = image.Substring(slash + 1);
            if (!CLAPI.Res.TryGet(modId, out ModResources resources))
            {
                EventLog.Warn("PIC_LOAD: no resources are mounted for '" + modId + "'. Call CLAPI.Res.For(\"" + modId + "\") first" + at + ".");
                return;
            }

            if (EV.Pics == null)
            {
                EventLog.Warn("PIC_LOAD: EV.Pics is not ready" + at + ".");
                return;
            }

            BDic<string, EvImg> dic = EV.Pics.OPc;
            float ox = r.Nm(3, 0f);
            float oy = r.Nm(4, 0f);
            Entry old;
            Loaded.TryGetValue(id, out old);
            if (old != null && old.ImageId == image && old.OriginX == ox && old.OriginY == oy && dic.ContainsKey(id) && dic[id] == old.Img)
            {
                return;
            }

            if (old == null && dic.ContainsKey(id))
            {
                EventLog.Warn("PIC_LOAD: id '" + id + "' is already used by the game; choose another id" + at + ".");
                return;
            }

            // 租约由登记项持有，到这个 id 换成别的图为止才释放。
            IResourceLease<Texture2D> lease = resources.Texture(path);
            EvImg img;
            try
            {
                img = BuildImg(id, lease.Value, ox, oy);
            }
            catch
            {
                lease.Dispose();
                throw;
            }

            List<EvImg> list = EV.Pics.AImgs;
            if (old != null)
            {
                list.Remove(old.Img);
            }

            dic[id] = img;
            list.Add(img);
            Loaded[id] = new Entry { ImageId = image, OriginX = ox, OriginY = oy, Img = img, Lease = lease };
            // 先登记新图再放旧租约：同一张图重登记时引用计数不会中途归零。
            old?.Lease?.Dispose();
            EventLog.Info("PIC_LOAD: '" + id + "' <- " + image + " (" + lease.Value.width + "x" + lease.Value.height + ")");
        }

        // PxlCharacter -> PxlPose -> PxlSequence -> PxlFrame -> PxlLayer -> PxlImage(纹理)，包成 EvImg。
        private static EvImg BuildImg(string id, Texture2D tex, float ox, float oy)
        {
            PxlCharacter pc = new PxlCharacter("cradleloader_pic_" + id, false);
            PxlImage pi = new PxlImage(pc);
            ImageTextureField().SetValue(pi, tex);
            pi.type = 0;
            pi.width = tex.width;
            pi.height = tex.height;
            var oimg = new Dictionary<PxlImage.PxlImageId, PxlImage>();
            oimg[pi.idkey] = pi;

            PxlPose pose = new PxlPose(pc);
            pose.title = id;
            pose.width = tex.width;
            pose.height = tex.height;
            PxlSequence sq = new PxlSequence(pose, 0);
            pose.ASq[0] = sq;
            PxlFrame frm = new PxlFrame(sq);
            frm.name = id;
            PxlLayer lay = new PxlLayer(frm);
            lay.name = id;
            lay.type = 0;
            lay.x = ox;
            lay.y = oy;
            lay.Img = pi;
            frm.ALay = new PxlLayer[] { lay };
            SequenceFramesField().SetValue(sq, new PxlFrame[] { frm });
            sq.width = tex.width;
            sq.height = tex.height;
            pc.createFromOther(new PxlPose[] { pose }, oimg);
            return new EvImg(id, frm);
        }

        private static FieldInfo ImageTextureField()
        {
            return fiPxlImageTexture ?? (fiPxlImageTexture = RequireField(typeof(PxlImage), "I"));
        }

        private static FieldInfo SequenceFramesField()
        {
            return fiPxlSequenceFrames ?? (fiPxlSequenceFrames = RequireField(typeof(PxlSequence), "AFrm"));
        }

        private static FieldInfo RequireField(Type type, string name)
        {
            FieldInfo fi = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (fi == null)
            {
                throw new InvalidOperationException("PIC_LOAD: " + type.Name + "." + name + " was not found in this game version.");
            }

            return fi;
        }
    }
}
