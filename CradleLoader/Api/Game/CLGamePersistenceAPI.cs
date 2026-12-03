using System;
using nel;
using CradleLoader.API;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        public static partial class Game
        {
            /// <summary>原版自动存档入口。写入在调用返回前完成。</summary>
            public static class Save
            {
                /// <summary>判断当前玩家与地图状态是否允许普通自动存档（原版 <c>COOK.canSave</c>）。</summary>
                public static bool CanAutosave => COOK.canSave();

                /// <summary>请求自动存档并返回原版是否接受了这次请求；世界还没建好、或原版拒绝时返回 <c>false</c>。Force 模式要求调用方先确认游戏状态安全。</summary>
                /// <exception cref="ArgumentException"><paramref name="mode"/> 不是本枚举定义的值。</exception>
                public static bool RequestAutosave(GameAutosaveMode mode = GameAutosaveMode.Normal)
                {
                    if (!Enum.IsDefined(typeof(GameAutosaveMode), mode))
                    {
                        throw new ArgumentException($"Unknown autosave mode: {mode}.", nameof(mode));
                    }

                    NelM2DBase game = GameBinding.NelM2D;
                    return game != null
                           && COOK.autoSave(game, is_bench: mode == GameAutosaveMode.Bench, force: mode == GameAutosaveMode.Force) != null;
                }
            }

            /// <summary>原版商店目录（<c>StoreManager</c>）的查询入口；商店目录是进程级对象，建好后一直存在。</summary>
            public static class Stores
            {
                /// <summary>按稳定商店键取得原版商店；本版本没有该商店时返回 <c>null</c>（不写游戏日志）。</summary>
                public static StoreManager Find(string storeKey)
                    => string.IsNullOrEmpty(storeKey) ? null : StoreManager.Get(storeKey, no_error: true);
            }
        }
    }
}
