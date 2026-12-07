using System;
using System.Collections.Generic;
using System.Reflection;
using CradleLoader.Drawing;
using CradleLoader.Res;
using UnityEngine;
using XX;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>
    /// An object in map coordinates with position, rotation, scale, and attached images and sprite sheet animations, owned by the current cast. Released automatically
    /// when the cast ends (Task completes, is canceled or throws); authors can <see cref="Dispose"/> it early. The drawing Surface has Map lifetime, so a missed release does not outlive a map change.
    /// </summary>
    public sealed class MagicObject : IDisposable, IMapDrawTarget
    {
        private readonly Assembly owner;
        private readonly List<MagicVisualHandle> attachments = new List<MagicVisualHandle>();
        private readonly string debugName;

        private DrawingSurface surface;
        private Vector2 position;
        private float rotation;
        private float scale = 1f;
        private bool active = true;
        private bool disposed;

        internal MagicObject(Assembly owner, string debugName)
        {
            this.owner = owner;
            this.debugName = debugName;
        }

        /// <summary>true once <see cref="Dispose"/> has been called.</summary>
        public bool IsDisposed => disposed;

        /// <summary>Map coordinates.</summary>
        public Vector2 Position
        {
            get => position;
            set
            {
                position = value;
                DrawingSurface live = LiveSurface;
                if (live != null)
                {
                    live.Position = new DrawPoint(value.x, value.y);
                }
            }
        }

        /// <summary>
        /// Movement per frame (tiles/frame). The middle layer does not apply it automatically; call <see cref="Advance"/> for steady movement.
        /// </summary>
        public Vector2 Velocity { get; set; }

        /// <summary>Radians.</summary>
        public float Rotation
        {
            get => rotation;
            set
            {
                rotation = value;
                ApplyTransforms();
            }
        }

        /// <summary>Uniform scale.</summary>
        public float Scale
        {
            get => scale;
            set
            {
                scale = value;
                ApplyTransforms();
            }
        }

        /// <summary>When off, the whole object stops drawing; attachments and resource leases are kept.</summary>
        public bool Active
        {
            get => active;
            set
            {
                active = value;
                DrawingSurface live = LiveSurface;
                if (live != null)
                {
                    live.Visible = value;
                }
            }
        }

        /// <summary>Moves by one Tick of <see cref="Velocity"/>. Does not move when clock is null.</summary>
        public void Advance(MagicClock clock)
        {
            if (clock != null)
            {
                Position = Position + Velocity * clock.DeltaFrames;
            }
        }

        /// <summary>
        /// Attaches a static image. For the <paramref name="resourceId"/> format see <see cref="MagicResourceId"/>.
        /// Throws <see cref="ObjectDisposedException"/> when the object is released, and <see cref="MagicResourceException"/> when the image fails to load.
        /// </summary>
        public MagicImageHandle AttachImage(string resourceId)
        {
            ThrowIfDisposed();

            IResourceLease<Texture2D> lease = MagicResourceId.LoadTexture(resourceId, owner);
            MagicImageHandle handle;
            try
            {
                handle = new MagicImageHandle(this, lease);
            }
            catch
            {
                lease.Dispose();
                throw;
            }

            BindToSurface(handle, handle.Draw);
            attachments.Add(handle);
            return handle;
        }

        /// <summary>Attaches an <see cref="MImage"/> (such as a field marked <c>[CLResource]</c>). The image's lifetime belongs to that field; releasing the handle does not release it.</summary>
        public MagicImageHandle AttachImage(MImage image)
        {
            ThrowIfDisposed();

            var handle = new MagicImageHandle(this, image);
            BindToSurface(handle, handle.Draw);
            attachments.Add(handle);
            return handle;
        }

        /// <summary>Attaches a registered sprite sheet animation; see <see cref="MagicAPI.RegisterAnimation"/>. Throws <see cref="MagicResourceException"/> when it is not registered.</summary>
        public MagicAnimationHandle AttachAnimation(string animationId)
        {
            ThrowIfDisposed();

            MagicAnimationSpec spec = MagicAnimations.Require(animationId);
            IResourceLease<Texture2D> lease = MagicResourceId.LoadTexture(spec.TextureResourceId, owner);
            MagicAnimationHandle handle;
            try
            {
                handle = new MagicAnimationHandle(this, spec, lease);
            }
            catch
            {
                lease.Dispose();
                throw;
            }

            BindToSurface(handle, handle.Draw);
            attachments.Add(handle);
            return handle;
        }

        // -- Drawing follow protocol ----------------

        /// <summary>
        /// Lets map Drawing follow this object. Explicit implementation; authors read coordinates from <see cref="Position"/>.
        /// Returns false after <see cref="Dispose"/> so the follower knows the target is gone. Turning off <see cref="Active"/> only affects drawing, not this return value.
        /// </summary>
        bool IMapDrawTarget.TryGetMapPosition(out DrawPoint position)
        {
            if (disposed)
            {
                position = default;
                return false;
            }

            position = new DrawPoint(this.position.x, this.position.y);
            return true;
        }

        internal void Tick(MagicClock clock)
        {
            // Iterate backwards: when an attachment is disposed and removed from the list during Tick, later items are not skipped.
            for (int i = attachments.Count - 1; i >= 0; i--)
            {
                attachments[i].Tick(clock);
            }
        }

        internal void Detach(MagicVisualHandle handle) => attachments.Remove(handle);

        /// <summary>Releases the object and all its attachments. Safe to call more than once; called automatically when the magic ends.</summary>
        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;

            // A handle's Dispose calls Detach and changes the list, so copy it before releasing each one.
            MagicVisualHandle[] snapshot = attachments.ToArray();
            attachments.Clear();
            foreach (MagicVisualHandle handle in snapshot)
            {
                handle.Dispose();
            }

            surface?.Dispose();
            surface = null;
        }

        /// <summary>
        /// The Surface if still usable. The Surface has <see cref="DrawLifetime.Map"/> lifetime; on a map change Drawing releases it first
        /// (the magic may still be finishing in the cancellation pump), and a released Surface throws on any use by Drawing's contract, so it is treated as absent here.
        /// </summary>
        private DrawingSurface LiveSurface => surface != null && !surface.IsDisposed ? surface : null;

        /// <summary>Creates the node for an attachment. Not created when the Surface was released by a map change; the handle stays unbound and later operations on it are silently skipped.</summary>
        private void BindToSurface(MagicVisualHandle handle, Action<DrawContext> draw)
        {
            DrawingSurface target = EnsureSurface();
            if (target != null)
            {
                handle.Bind(target.Add(draw));
            }
        }

        private DrawingSurface EnsureSurface()
        {
            if (surface != null)
            {
                return surface.IsDisposed ? null : surface;
            }

            surface = DrawingAPI.CreateSurface(new DrawingSurfaceOptions
            {
                Space = DrawSpace.Map,
                Plane = DrawPlane.WorldActors,
                Lifetime = DrawLifetime.Map,
                DebugName = debugName,
            });
            surface.Position = new DrawPoint(position.x, position.y);
            surface.Visible = active;
            return surface;
        }

        private void ApplyTransforms()
        {
            foreach (MagicVisualHandle handle in attachments)
            {
                handle.ApplyTransform();
            }
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(MagicObject));
            }
        }
    }
}
