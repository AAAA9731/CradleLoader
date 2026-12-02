using System;
using nel;

namespace CradleLoader.API
{
    /// <summary>
    /// 一个物品存储容器：主背包、贵重品、强化品与住宅仓库各是一个实例，入口在 <c>CLAPI.Game.Inventory</c> 下。
    /// grade（品级）范围 0–4，本层会校验，避免越界值被游戏静默错放或写坏库存。
    /// </summary>
    public sealed class GameStorage : GameInstance
    {
        // ── 事件（处理函数的 sender 是这个实例）────────────────────────────────

        internal GameCallbackChannel<InventoryChangedCallbackData> itemAddedChannel;

        /// <summary>物品实际加入该存储实例后触发。</summary>
        public event EventHandler<InventoryChangedCallbackData> ItemAdded
        {
            add => Subscribe(ref itemAddedChannel, value, "GameStorage.ItemAdded");
            remove => itemAddedChannel?.Remove(value);
        }

        internal GameCallbackChannel<InventoryChangedCallbackData> itemRemovedChannel;

        /// <summary>物品实际从该存储实例移除后触发。</summary>
        public event EventHandler<InventoryChangedCallbackData> ItemRemoved
        {
            add => Subscribe(ref itemRemovedChannel, value, "GameStorage.ItemRemoved");
            remove => itemRemovedChannel?.Remove(value);
        }

        internal GameCallbackChannel<ItemsTransferredCallbackData> itemsTransferredChannel;

        /// <summary>该存储实例参与的物品转移完成后触发。</summary>
        public event EventHandler<ItemsTransferredCallbackData> ItemsTransferred
        {
            add => Subscribe(ref itemsTransferredChannel, value, "GameStorage.ItemsTransferred");
            remove => itemsTransferredChannel?.Remove(value);
        }

        internal GameCallbackChannel<StorageClearedCallbackData> clearedChannel;

        /// <summary>
        /// 该非空存储实例被清空后触发。模组调用 <see cref="Clear"/> 会触发，游戏自己清空（原版直接调用 <c>ItemStorage.clearAllItems</c>）也会触发；
        /// 清空前已经是空的不触发；新游戏/读档重建世界期间，以及 <c>copyFrom</c> / <c>readBinaryFrom</c> 整体覆盖内容时的清空也不触发。
        /// </summary>
        public event EventHandler<StorageClearedCallbackData> Cleared
        {
            add => Subscribe(ref clearedChannel, value, "GameStorage.Cleared");
            remove => clearedChannel?.Remove(value);
        }

        /// <summary>最大品级下标：游戏的 <c>NelItem.GRADE_MAX</c> 是品级个数（5），最大下标为它减 1。</summary>
        const int MaxGrade = NelItem.GRADE_MAX - 1;

        static readonly InstanceTable<ItemStorage, GameStorage> Table = new();

        readonly ItemStorage storage;

        GameStorage(ItemStorage storage)
        {
            this.storage = storage;
        }

        internal static GameStorage Wrap(ItemStorage native) => Table.Get(native, static n => new GameStorage(n));

        internal static GameStorage Peek(ItemStorage native) => Table.Peek(native);

        internal static void SweepStorages() => Table.Sweep();

        internal static void InvalidateAllStorages() => Table.InvalidateAll();

        ItemStorage Native => IsValid ? storage : null;

        private protected override bool IsNativeAlive => storage != null;

        private protected override string Describe() => $"GameStorage({SafeName()})";

        /// <summary>获取该存储容器可容纳的行数。</summary>
        public int CapacityRows => Read(static s => s.row_max, 0);

        /// <summary>判断该存储容器是否按物品等级分组存放。</summary>
        public bool SplitsByGrade => Read(static s => s.grade_split, false);

        /// <summary>获取或设置该存储容器是否允许存放水类物品。</summary>
        public bool AcceptsWater
        {
            get => Read(static s => s.water_stockable, false);
            set
            {
                EnsureUsable();
                ItemStorage s = Native;
                if (s == null)
                {
                    return;
                }

                try
                {
                    s.water_stockable = value;
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, "GameStorage.AcceptsWater");
                }
            }
        }

        /// <summary>统计该存储容器中的指定物品数量。<paramref name="grade"/> 传 -1 表示不分品级合计。</summary>
        public int Count(GameItem item, int grade = -1)
        {
            ItemStorage s = Native;
            NelItem native = item?.NativeItem;
            if (s == null || native == null)
            {
                return 0;
            }

            try
            {
                return s.getCount(native, grade);
            }
            catch (Exception)
            {
                return 0;
            }
        }

        /// <summary>判断指定物品能否放入该存储容器；走游戏入库演算的空跑模式，结果与真实放入一致。</summary>
        public bool CanAdd(GameItem item, int count = 1, int grade = 0)
        {
            ItemStorage s = Native;
            NelItem native = item?.NativeItem;
            if (s == null || native == null || count <= 0 || !ValidGrade(grade))
            {
                return false;
            }

            try
            {
                return s.Add(native, count, grade, false, false) >= count;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>向该存储容器加入物品，返回实际加入的数量；放不下时是部分成功，调用方需按返回值结算。</summary>
        public int Add(GameItem item, int count = 1, int grade = 0)
        {
            EnsureUsable();

            ItemStorage s = Native;
            NelItem native = item?.NativeItem;
            if (s == null || native == null || count <= 0 || !ValidGrade(grade))
            {
                return 0;
            }

            try
            {
                return s.Add(native, count, grade, true, true);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "GameStorage.Add");
                return 0;
            }
        }

        /// <summary>从该存储容器移除指定数量的物品；数量不够时一个都不扣，返回 <c>false</c>，避免半扣坑玩家。</summary>
        public bool Reduce(GameItem item, int count = 1, int grade = -1)
        {
            EnsureUsable();

            ItemStorage s = Native;
            NelItem native = item?.NativeItem;
            if (s == null || native == null || count <= 0)
            {
                return false;
            }

            if (grade != -1 && !ValidGrade(grade))
            {
                return false;
            }

            try
            {
                int before = s.getCount(native, grade);
                if (before < count)
                {
                    return false;
                }

                s.Reduce(native, count, grade, true);
                return s.getCount(native, grade) == before - count;
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "GameStorage.Reduce");
                return false;
            }
        }

        /// <summary>
        /// 清空该存储容器中的全部物品；<paramref name="newCapacity"/> 传 -1 表示保持当前容量。
        /// 清空事件由 <c>ItemStorage.clearAllItems(int)</c> 的补丁统一发布（见 <see cref="Cleared"/>），这里不再重复发。
        /// </summary>
        public void Clear(int newCapacity = -1)
        {
            EnsureUsable();

            ItemStorage s = Native;
            if (s == null)
            {
                return;
            }

            try
            {
                // 原生方法拿到的 _max 就是清空后的容量，-1 要先换成当前容量，否则会把容量设成负数。
                s.clearAllItems(newCapacity < 0 ? s.row_max : newCapacity);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "GameStorage.Clear");
            }
        }

        /// <summary>使用该存储容器中的指定物品，返回游戏给出的使用结果码（含义由物品决定）；玩家不在场时返回 0。</summary>
        public int Use(GameItem item, int grade = 0)
        {
            EnsureUsable();

            ItemStorage s = Native;
            NelItem native = item?.NativeItem;
            if (s == null || native == null || !ValidGrade(grade))
            {
                return 0;
            }

            PR player = GameBinding.Player;
            if (player == null)
            {
                return 0;
            }

            try
            {
                int result = native.Use(player, s, grade, null);
                GameItem.PublishUsed(item, grade, result);
                return result;
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "GameStorage.Use");
                return 0;
            }
        }

        /// <summary>从该存储容器取出物品并在当前地图生成掉落物；数量不够或缺地图/玩家时返回 <c>null</c>。</summary>
        public GameDrop Drop(GameItem item, int count = 1, int grade = 0)
        {
            EnsureUsable();

            ItemStorage s = Native;
            NelItem native = item?.NativeItem;
            if (s == null || native == null || count <= 0 || !ValidGrade(grade))
            {
                return null;
            }

            NelItemManager manager = GameBinding.ItemManager;
            PR player = GameBinding.Player;
            if (manager == null || player == null)
            {
                return null;
            }

            try
            {
                if (s.getCount(native, grade) < count || !s.Reduce(native, count, grade, true))
                {
                    return null;
                }

                float x = player.x;
                float y = player.y;
                manager.dropManual(native, count, grade, x, y, 0f, 0f, null, false, default);
                return new GameDrop(item, count, grade, new GameVector2(x, y));
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "GameStorage.Drop");
                return null;
            }
        }

        static bool ValidGrade(int grade) => grade >= 0 && grade <= MaxGrade;

        /// <summary>容器里现在有没有东西；读物品行列表本身而非 UI 按钮数量，后者不在界面显示时不存在。</summary>
        static bool HasAnything(ItemStorage s)
        {
            try
            {
                return s.ARow != null && s.ARow.Count > 0;
            }
            catch (Exception)
            {
                // 问不出来就当作非空，避免漏发清空事件。
                return true;
            }
        }

        /// <summary>清空前判断存储是否非空，供清空补丁记下"清空前的状态"。与原先 <see cref="Clear"/> 的判断一致：行数为 0 或行列表里没有东西都算空。</summary>
        internal static bool IsNonEmpty(ItemStorage s) => s.row_max > 0 && HasAnything(s);

        /// <summary>
        /// 发布 <see cref="Cleared"/>，由 <c>ItemStorage.clearAllItems(int)</c> 的补丁在清空完成后调用（模组的 <see cref="Clear"/> 与游戏自己的清空都走这一处）。
        /// 没有包装器就没有订阅者，直接返回。
        /// </summary>
        internal static void PublishCleared(ItemStorage native, int newCapacityRows)
        {
            GameStorage wrapper = Peek(native);
            wrapper?.clearedChannel?.Publish(wrapper, () => new StorageClearedCallbackData(wrapper, newCapacityRows));
        }

        string SafeName()
        {
            try
            {
                return storage?.localized_name;
            }
            catch (Exception)
            {
                return null;
            }
        }

        TValue Read<TValue>(Func<ItemStorage, TValue> read, TValue fallback)
        {
            ItemStorage s = Native;
            if (s == null)
            {
                return fallback;
            }

            try
            {
                return read(s);
            }
            catch (Exception)
            {
                return fallback;
            }
        }
    }
}
