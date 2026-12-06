using System;
using System.Collections.Generic;
using CradleLoader.Save;

namespace CradleLoader.Addons.Runtime
{
    public interface IAddonStateStore
    {
        bool IsObtained(string id);
        bool IsEnabled(string id);
    }

    [CLSaveData("cl.addons/state")]
    internal sealed class AddonSaveData : ICLSaveDataLoaded
    {
        public Dictionary<string, bool> Obtained = new Dictionary<string, bool>(StringComparer.Ordinal);
        public Dictionary<string, bool> Enabled = new Dictionary<string, bool>(StringComparer.Ordinal);

        // 存档里写的是 null 时补回空表。
        public void OnLoaded(int storedVersion)
        {
            Obtained ??= new Dictionary<string, bool>(StringComparer.Ordinal);
            Enabled ??= new Dictionary<string, bool>(StringComparer.Ordinal);
        }
    }

    internal sealed class AddonStateStore : IAddonStateStore
    {
        private readonly Func<AddonSaveData> current;

        internal AddonStateStore(Func<AddonSaveData> current) =>
            this.current = current ?? throw new ArgumentNullException(nameof(current));

        public bool IsObtained(string id) => Read(current().Obtained, id);
        public bool IsEnabled(string id) => Read(current().Enabled, id);
        internal void SetObtained(string id, bool value) => current().Obtained[id] = value;
        internal void SetEnabled(string id, bool value) => current().Enabled[id] = value;

        private static bool Read(IReadOnlyDictionary<string, bool> values, string id) =>
            id != null && values.TryGetValue(id, out bool value) && value;
    }
}
