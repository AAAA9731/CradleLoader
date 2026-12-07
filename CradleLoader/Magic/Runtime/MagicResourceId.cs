using System;
using System.Reflection;
using CradleLoader.Res;
using UnityEngine;

namespace CradleLoader.Magic.Runtime
{
    /// <summary>Thrown when a resource Id fails to resolve or load; ends the current cast without affecting other magic.</summary>
    public sealed class MagicResourceException : Exception
    {
        /// <summary>Creates it with a message and an optional inner exception.</summary>
        public MagicResourceException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// <summary>
    /// Parsing rules of <c>resourceId</c> in <c>AttachImage</c> and animation specs.
    ///
    /// Two forms:
    /// <list type="bullet">
    ///   <item><c>"effects/fireball.png"</c>: mounted under the mod that declares this magic (the assembly simple name is the modId).</item>
    ///   <item><c>"othermod:shared/spark.png"</c>: explicit modId, for borrowing resources another mod has mounted.</item>
    /// </list>
    /// Mount points, import settings and caching belong to CradleLoader.Res; this only splits the id and reports errors.
    /// </summary>
    internal static class MagicResourceId
    {
        internal static IResourceLease<Texture2D> LoadTexture(string resourceId, Assembly owner)
        {
            if (string.IsNullOrEmpty(resourceId))
            {
                throw new MagicResourceException("The resource id is empty.");
            }

            Split(resourceId, owner, out string modId, out string path);

            try
            {
                // No prefix: this mod's own Res folder, mounted once under a separate namespace (same as Map/Internal/MapCustomImages). With a prefix borrowing from another mod, taken as is.
                if (resourceId.IndexOf(':') < 0 && owner != null)
                {
                    return OwnResources(owner).Texture(path);
                }

                return CLAPI.Res.For(modId).Texture(path);
            }
            catch (Exception ex)
            {
                throw new MagicResourceException(
                    "Failed to load the magic texture '" + path + "' of mod '" + modId + "'.", ex);
            }
        }

        static readonly System.Collections.Generic.Dictionary<Assembly, ModResources> ownResources =
            new System.Collections.Generic.Dictionary<Assembly, ModResources>();

        /// <summary>The mod's own Res folder (Res/ of the mod package), mounted under "assembly name#magic", separate from the mod's own CLAPI.Res.For(...) mounts.</summary>
        static ModResources OwnResources(Assembly owner)
        {
            if (!ownResources.TryGetValue(owner, out ModResources result))
            {
                result = CLAPI.Res.For(owner.GetName().Name + "#magic").Mount(CLAPI.Paths.DefaultResRootOf(owner));
                ownResources[owner] = result;
            }

            return result;
        }

        internal static void Split(string resourceId, Assembly owner, out string modId, out string path)
        {
            int separator = resourceId.IndexOf(':');
            if (separator < 0)
            {
                modId = owner?.GetName().Name
                    ?? throw new MagicResourceException(
                        "The resource id '" + resourceId + "' has no mod prefix and the owning assembly is unknown.");
                path = resourceId;
                return;
            }

            modId = resourceId.Substring(0, separator);
            path = resourceId.Substring(separator + 1);

            if (modId.Length == 0 || path.Length == 0)
            {
                throw new MagicResourceException(
                    "The resource id '" + resourceId + "' must be written as 'modId:path' or just 'path'.");
            }
        }
    }
}
