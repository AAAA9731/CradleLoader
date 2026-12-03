using nel;

namespace CradleLoader.API
{
    /// <summary>原版的一个商店。商店目录是进程级对象，建好后一直存在，实例不会失效。入口是 <c>CLAPI.Game.Stores.Find</c>。</summary>
    public sealed class GameStore : GameInstance<StoreManager>
    {
        static readonly InstanceTable<StoreManager, GameStore> Table = new();

        GameStore(StoreManager store) : base(store)
        {
        }

        /// <summary>按商店键解析；本版本没有该商店时返回 <c>null</c>。</summary>
        internal static GameStore Resolve(string storeKey)
        {
            if (string.IsNullOrEmpty(storeKey))
            {
                return null;
            }

            // no_error: true——没有这个商店是调用方的正常分支。
            StoreManager native = GameCall.Read(() => StoreManager.Get(storeKey, no_error: true), null, "Game.Stores.Find");
            return Table.Get(native, static n => new GameStore(n));
        }

        private protected override bool IsNativeAlive => true;

        private protected override string Describe() => $"GameStore({Key})";

        /// <summary>商店在原版目录中的稳定键。</summary>
        public string Key => native.name;

        /// <summary>该商店是否属于会在地图间移动的流动商店。</summary>
        public bool IsWandering => Read(static s => s.wandering);

        /// <summary>刷新库存，返回是否执行成功；<paramref name="remake"/> 为真时完整重建。</summary>
        public bool Refresh(bool remake = false) => Act(s =>
        {
            s.need_summon_flush = remake ? StoreManager.MODE.REMAKE : StoreManager.MODE.FLUSH;
            s.countItems();
        });
    }
}
