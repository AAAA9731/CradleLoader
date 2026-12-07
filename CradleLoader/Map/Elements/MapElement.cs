#nullable enable
using System;
using CradleLoader.Res.Pxls;
using m2d;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// Base class of custom map elements. Markers in a map whose key matches a <see cref="CLMapElementAttribute"/> prefix become instances of this class on entering the map.
    /// All callbacks run on the game main thread; an exception thrown by one callback is logged by the framework and does not affect other elements.
    /// </summary>
    public abstract class MapElement
    {
        private MapElementLp? owner;
        private readonly MapElementAppearance look = new MapElementAppearance();

        /// <summary>Marker key.</summary>
        public string Key => owner?.key ?? "";

        /// <summary>Name of the layer it is on.</summary>
        public string LayerName => owner?.Lay?.name ?? "";

        /// <summary>The map it is on.</summary>
        public Map2d? Map => owner?.Mp;

        /// <summary>Left edge, in map tiles (same as the marker's mapx).</summary>
        public float X => owner?.mapx ?? 0f;

        /// <summary>Top edge, in map tiles (same as the marker's mapy).</summary>
        public float Y => owner?.mapy ?? 0f;

        /// <summary>Width, in map tiles (same as the marker's mapw).</summary>
        public float Width => owner?.mapw ?? 0f;

        /// <summary>Height, in map tiles (same as the marker's maph).</summary>
        public float Height => owner?.maph ?? 0f;

        /// <summary>Focus X, in map tiles (same as the marker's mapfocx).</summary>
        public float FocusX => owner?.mapfocx ?? 0f;

        /// <summary>Focus Y, in map tiles (same as the marker's mapfocy).</summary>
        public float FocusY => owner?.mapfocy ?? 0f;

        /// <summary>true while the player's hitbox overlaps the element's rectangle.</summary>
        public bool IsPlayerInside => owner?.IsPlayerInside() ?? false;

        /// <summary>
        /// First value of <paramref name="key"/> in the marker description (META); <c>null</c> if the key is not there.
        /// </summary>
        public string? Param(string key)
        {
            string[] values = ParamValues(key);
            return values.Length > 0 ? values[0] : null;
        }

        /// <summary>All values of <paramref name="key"/> in the marker description; an empty array if the key is not there.</summary>
        public string[] ParamValues(string key) => owner?.ParamValues(key) ?? Array.Empty<string>();

        /// <summary>
        /// Shows the animation of pose <paramref name="pose"/>. If the resource is not ready, it shows once ready; switching to a different resource or pose starts from frame 0.
        /// </summary>
        /// <param name="pxls">The mod's PXLS handle.</param>
        /// <param name="pose">Pose name.</param>
        /// <param name="loop">When false, stops on the last frame after playing.</param>
        protected void SetAppearance(PxlsCharacterHandle pxls, string pose, bool loop = true)
        {
            look.Set(pxls, pose, loop);
        }

        /// <summary>Switches to another pose of the same resource. No effect if <see cref="SetAppearance"/> has not been called.</summary>
        protected void PlayPose(string pose, bool loop = true)
        {
            look.Play(pose, loop);
        }

        /// <summary>Whether a non-looping pose has finished playing.</summary>
        public bool IsPoseFinished => look.IsFinished;

        /// <summary>Stops showing it.</summary>
        protected void ClearAppearance()
        {
            look.Clear();
        }

        /// <summary>Offset of the appearance, in pixels.</summary>
        protected Vector2 AppearanceOffset
        {
            get => look.Offset;
            set => look.Offset = value;
        }

        /// <summary>When true, the appearance is mirrored horizontally.</summary>
        protected bool Flip
        {
            get => look.Flip;
            set => look.Flip = value;
        }

        /// <summary>
        /// Reads a story flag (vanilla SF, the same table as <c>CLAPI.Game.Progress.GetStoryFlag</c>). The key is automatically prefixed with <c>CLE_&lt;Prefix&gt;_&lt;map key&gt;_&lt;marker key&gt;_</c>, followed by <paramref name="name"/>.
        /// </summary>
        /// <returns>0..255; 0 if never set.</returns>
        protected int GetStoryFlag(string name) => COOK.getSF(FlagKey(name));

        /// <summary>
        /// Writes a story flag (vanilla SF, the same table as <c>CLAPI.Game.Progress.SetStoryFlag</c>). The key gets the prefix above. The value must be in 0..255; otherwise it throws and nothing is written.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not between 0 and 255.</exception>
        protected void SetStoryFlag(string name, int value)
        {
            string key = FlagKey(name);
            if (value < 0 || value > 255) throw new ArgumentOutOfRangeException(nameof(value), value, "Story flags are stored as bytes; the value must be 0 to 255.");
            COOK.setSF(key, value);
        }

        /// <summary>Called on entering the map. <see cref="CLElementParamAttribute"/> properties are already filled in.</summary>
        protected virtual void OnEnter() { }

        /// <summary>
        /// Called every frame while the map is active. <paramref name="ts"/> is in the same unit as <c>Map2d.TS</c>; 1 is 1/60 of a second.
        /// </summary>
        protected virtual void OnUpdate(float ts) { }

        /// <summary>Called on leaving the map. Only called if <see cref="OnEnter"/> was called.</summary>
        protected virtual void OnLeave() { }

        /// <summary>Called when the player's hitbox starts overlapping the element's rectangle. If the player is already inside on entering the map, it is called on the next frame.</summary>
        protected virtual void OnPlayerEnter() { }

        /// <summary>Called when the player's hitbox leaves the element's rectangle. Not called on leaving the map.</summary>
        protected virtual void OnPlayerExit() { }

        /// <summary>When true, sets up an inspect event (the player presses the inspect key on the element).</summary>
        protected virtual bool Checkable => false;

        /// <summary>
        /// Inspect hint text. Resolved like vanilla <c>check_desc_name</c>: a TX key first, otherwise shown as is; <c>null</c> uses the default hint.
        /// Read after <see cref="OnEnter"/> on entering the map.
        /// </summary>
        protected virtual string? CheckDescription => null;

        /// <summary>Called when the player inspects the element; runs inside a vanilla event.</summary>
        protected virtual void OnCheck() { }

        /// <summary>Called when a script or puzzle activates the element (vanilla <c>activate()</c>).</summary>
        protected virtual void OnActivate() { }

        /// <summary>Called when a script or puzzle deactivates the element (vanilla <c>deactivate()</c>).</summary>
        protected virtual void OnDeactivate() { }

        /// <summary>
        /// Runs a script inside a vanilla event (vanilla event command text, one command per line). The script is inserted at the front of the event queue as a new event and runs after the current event ends.
        /// </summary>
        protected void Run(string script)
        {
            if (script == null) throw new ArgumentNullException(nameof(script));
            if (owner == null) throw new InvalidOperationException("The element is not on a map.");
            owner.RunScript(script);
        }

        internal void Attach(MapElementLp lp)
        {
            owner = lp;
        }

        internal MapElementAppearance Look => look;

        internal void InvokeEnter() => OnEnter();

        internal void InvokeUpdate(float ts) => OnUpdate(ts);

        internal void InvokeLeave() => OnLeave();

        internal void InvokePlayerEnter() => OnPlayerEnter();

        internal void InvokePlayerExit() => OnPlayerExit();

        internal bool InvokeCheckable() => Checkable;

        internal string? InvokeCheckDescription() => CheckDescription;

        internal void InvokeCheck() => OnCheck();

        internal void InvokeActivate() => OnActivate();

        internal void InvokeDeactivate() => OnDeactivate();

        private string FlagKey(string name)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("Flag name cannot be empty.", nameof(name));
            if (owner == null || owner.Mp == null) throw new InvalidOperationException("The element is not on a map.");
            return "CLE_" + owner.Prefix + "_" + owner.Mp.key + "_" + Key + "_" + name;
        }
    }
}
