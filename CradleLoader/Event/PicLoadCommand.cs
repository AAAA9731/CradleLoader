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
    /// Built-in command <c>PIC_LOAD &lt;id&gt; &lt;ModId/path&gt; [origin_x origin_y]</c>: registers a mod resource (<c>ModId/path</c>, image loaded through <c>CLAPI.Res</c>)
    /// as <c>&lt;id&gt;</c> in the game's picture table, to be shown with the <c>PIC</c> commands. The mod must first call <c>CLAPI.Res.For("ModId")</c> to mount its resources.
    /// Replaces the image when the same id is given a different one; refuses an id that matches an existing vanilla picture.
    /// </summary>
    internal static class PicLoadCommand
    {
        private sealed class Entry
        {
            internal string ImageId;
            internal EvImg Img;
            // The texture's reference count lives on the lease, which is released when the lease is finalized by GC; the registration must hold it,
            // or the texture drops to zero, gets unloaded and the picture goes blank. Released only when the image is replaced.
            internal IResourceLease<Texture2D> Lease;
            // The origin is stored in the registration so a change of origin alone on the same image can be detected and rebuilt.
            internal float OriginX;
            internal float OriginY;
        }

        private static readonly Dictionary<string, Entry> Loaded = new Dictionary<string, Entry>(StringComparer.Ordinal);

        // PixelLiner is not publicized; these two private fields are read through reflection.
        private static FieldInfo fiPxlImageTexture;
        private static FieldInfo fiPxlSequenceFrames;

        /// <summary>Consumes one PIC_LOAD line. Preread and run each call it once; calling it again for the same image does not register it twice.</summary>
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

        // at is the location appended to error messages (EventLine.At), computed by Handle.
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

            // The lease is held by the registration and released only when this id is given another image.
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
            // Register the new image before releasing the old lease: re-registering the same image never drops its reference count to zero midway.
            old?.Lease?.Dispose();
            EventLog.Info("PIC_LOAD: '" + id + "' <- " + image + " (" + lease.Value.width + "x" + lease.Value.height + ")");
        }

        // PxlCharacter -> PxlPose -> PxlSequence -> PxlFrame -> PxlLayer -> PxlImage (texture), wrapped as EvImg.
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
