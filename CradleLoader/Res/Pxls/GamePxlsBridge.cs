using System;
using System.Collections.Generic;
using PixelLiner;

namespace CradleLoader.Res.Pxls
{
    /// <summary>
    /// Read-only borrowing of the game's PXLS: looks up the title in the game's global <c>PxlsLoader</c> dictionary and projects the result as a <see cref="GamePxlsLease"/>; no reloading, no atlas copy.
    /// </summary>
    public static class GamePxlsBridge
    {
        private static readonly Dictionary<GamePxlsId, List<GamePxlsLease>> Outstanding =
            new Dictionary<GamePxlsId, List<GamePxlsLease>>();

        /// <summary>
        /// Borrows a game PXLS. Returns a handle immediately; the game resource may not be loaded yet, and <see cref="GamePxlsLease.IsReady"/> tells later whether it is.
        /// </summary>
        public static GamePxlsLease Borrow(GamePxlsId id)
        {
            if (id.IsEmpty)
                throw new ArgumentException("Cannot borrow an empty game PXLS id.", nameof(id));

            GamePxlsLease lease = new GamePxlsLease(id);

            lock (Outstanding)
            {
                if (!Outstanding.TryGetValue(id, out List<GamePxlsLease> leases))
                    Outstanding[id] = leases = new List<GamePxlsLease>();
                leases.Add(lease);
            }

            Refresh(lease);
            return lease;
        }

        /// <summary>Logical path overload; throws <see cref="ArgumentException"/> for an invalid path.</summary>
        public static GamePxlsLease Borrow(string logicalPath) => Borrow(GamePxlsId.Parse(logicalPath));

        /// <summary>
        /// Looks up the game's dictionary again and clears the handle's stale references when not found. The handle's <c>Character</c>, <c>Image</c> and <c>IsReady</c> call this on every read, so it rarely needs calling directly.
        /// </summary>
        public static bool Refresh(GamePxlsLease lease)
        {
            if (lease == null)
                throw new ArgumentNullException(nameof(lease));
            if (lease.IsReleased)
                return false;

            foreach (string title in CandidateTitles(lease.Id))
            {
                PxlCharacter character;
                try
                {
                    character = PxlsLoader.getPxlCharacter(title);
                }
                catch (Exception)
                {
                    // The game's dictionary may be inconsistent mid-load; treat a failed lookup as "not ready yet" and try again next frame.
                    continue;
                }

                if (character == null)
                    continue;

                XX.MImage image;
                try
                {
                    // no_make_mi: take only the MImage the game built; do not create one for it.
                    image = XX.MTRX.getMI(character, no_make_mi: true);
                }
                catch (Exception)
                {
                    // getMI may throw before the game has built the MImage; treat it as "no image yet".
                    image = null;
                }

                lease.Title = title;
                lease.Bind(character, image);
                return true;
            }

            // The game unloaded this character: do not keep the stale objects.
            lease.Bind(null, null);
            return false;
        }

        /// <summary>
        /// Title candidate chain. The game uses inconsistent keys across resource families (some the full logical path with folder,
        /// some only the PXLS name), so candidates are tried most specific first, stopping at the first hit;
        /// <see cref="GamePxlsLease.Title"/> records the one that actually matched, for troubleshooting.
        /// </summary>
        public static IEnumerable<string> CandidateTitles(GamePxlsId id)
        {
            if (id.IsEmpty)
                yield break;

            yield return id.LogicalPath;

            string name = id.Name;
            if (!string.Equals(name, id.LogicalPath, StringComparison.Ordinal))
                yield return name;
        }

        /// <summary>Number of borrows not yet released, for diagnosing "was anything leaked after the event ended".</summary>
        public static int OutstandingCount(GamePxlsId id)
        {
            lock (Outstanding)
            {
                return Outstanding.TryGetValue(id, out List<GamePxlsLease> leases) ? leases.Count : 0;
            }
        }

        internal static void Forget(GamePxlsLease lease)
        {
            lock (Outstanding)
            {
                if (!Outstanding.TryGetValue(lease.Id, out List<GamePxlsLease> leases))
                    return;

                leases.Remove(lease);
                if (leases.Count == 0)
                    Outstanding.Remove(lease.Id);
            }
        }

        /// <summary>Revokes all borrows. Only drops references; never touches the lifetime of the game's objects.</summary>
        internal static int ReleaseAll()
        {
            List<GamePxlsLease> all = new List<GamePxlsLease>();

            lock (Outstanding)
            {
                foreach (List<GamePxlsLease> leases in Outstanding.Values)
                    all.AddRange(leases);
                Outstanding.Clear();
            }

            foreach (GamePxlsLease lease in all)
                lease.Release();

            return all.Count;
        }
    }
}
