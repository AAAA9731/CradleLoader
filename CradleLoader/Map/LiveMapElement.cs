using System;
using m2d;
using CradleLoader.Map.Internal;

namespace CradleLoader.Map
{
    /// <summary>Handle to one CP/PIC in the current map; invalid after it is deleted or the map changes.</summary>
    public sealed class LiveMapElement
    {
        readonly LiveMap owner;
        readonly M2Puts element;
        bool removed;

        internal LiveMapElement(LiveMap owner, M2Puts element)
        {
            this.owner = owner;
            this.element = element;
        }

        /// <summary>Whether this element is still on the current map.</summary>
        public bool IsValid
        {
            get
            {
                try { return !removed && owner.IsValid && element != null && element.index >= 0; }
                catch (Exception) { return false; }
            }
        }

        /// <summary>Element kind: chip or picture.</summary>
        public MapElementKind Kind => element is M2Picture ? MapElementKind.Picture : MapElementKind.Chip;
        /// <summary>Name of the layer the element is on.</summary>
        public string LayerName => Read(static e => e.Lay?.name, null);
        /// <summary>Image source of the element, i.e. vanilla <c>M2Puts.src</c>.</summary>
        public string ImageSource => Read(static e => e.src, null);
        /// <summary>Element X, in tiles.</summary>
        public float X => Read(e => e is M2Picture ? e.mapcx : e.mapx, 0f);
        /// <summary>Element Y, in tiles.</summary>
        public float Y => Read(e => e is M2Picture ? e.mapcy : e.mapy, 0f);
        /// <summary>Element rotation.</summary>
        public int Rotation => Read(static e => e.rotation, 0);
        /// <summary>Whether the element is flipped.</summary>
        public bool Flip => Read(static e => e.flip, false);
        /// <summary>Element opacity, as a percentage from 0 to 100.</summary>
        public int OpacityPercent => Read(static e => (int)e.opacity, 0);

        /// <summary>Moves the element; Chip uses tile coordinates, Picture uses center coordinates.</summary>
        public void MoveTo(float x, float y)
        {
            EnsureUsable();
            MapFormat.RequireFinite(x, y, nameof(x));
            M2MapLayer layer = element.Lay;

            if (element is M2Chip chip)
            {
                if (x != (int)x || y != (int)y)
                {
                    throw new ArgumentException("Chip coordinates must be whole map cells.");
                }
                layer.translateChip(chip, checked((int)x), checked((int)y), false);
            }
            else if (element is M2Picture picture)
            {
                Relink(layer, () => picture.finePos(
                    x * layer.CLEN, y * layer.CLEN, picture.rotR, true));
                return;
            }

            owner.RefreshLayer(layer);
        }

        /// <summary>Changes opacity, rotation and flip immediately, and updates the spatial index, cfg and mesh to match.</summary>
        public void SetAppearance(int opacityPercent, int rotation, bool flip)
        {
            EnsureUsable();
            int opacity = MapFormat.RequireOpacity(opacityPercent, nameof(opacityPercent));
            M2MapLayer layer = element.Lay;
            float pictureCenterX = element is M2Picture picture ? picture.mapcx * layer.CLEN : 0f;
            float pictureCenterY = element is M2Picture picture2 ? picture2.mapcy * layer.CLEN : 0f;

            Relink(layer, () =>
            {
                element.opacity = (byte)opacity;
                element.flip = flip;
                if (element is M2Chip chip)
                {
                    chip.rotation = MapFormat.NormalizeQuarterTurns(rotation);
                    chip.inputRots(true);
                }
                else if (element is M2Picture currentPicture)
                {
                    currentPicture.finePos(
                        pictureCenterX,
                        pictureCenterY,
                        rotation / 180f * (float)Math.PI,
                        true);
                }
            });
        }

        /// <summary>Removes the element from the current map immediately. Safe to call more than once; returns <c>false</c> from the second call on.</summary>
        public bool Remove()
        {
            if (removed)
            {
                return false;
            }

            EnsureUsable();
            M2MapLayer layer = element.Lay;
            bool changed = layer.removeChip(element, false, false, true);
            removed = changed;
            if (changed)
            {
                owner.RefreshLayer(layer);
            }
            return changed;
        }

        void EnsureUsable()
        {
            owner.EnsureUsable();
            if (removed || element == null || element.index < 0)
            {
                throw new InvalidMapElementException();
            }
        }

        void Relink(M2MapLayer layer, Action mutation)
        {
            layer.connectImgLink(element, Map2d.CONNECTIMG.DELETE_TEMP, true);
            try
            {
                mutation();
            }
            finally
            {
                layer.connectImgLink(element, Map2d.CONNECTIMG.ASSIGN, false);
                owner.RefreshLayer(layer);
            }
        }

        TValue Read<TValue>(Func<M2Puts, TValue> read, TValue fallback)
        {
            if (!IsValid)
            {
                return fallback;
            }
            try { return read(element); }
            catch (Exception) { return fallback; }
        }
    }
}
