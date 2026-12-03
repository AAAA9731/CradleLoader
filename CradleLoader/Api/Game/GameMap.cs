using System;
using m2d;

namespace CradleLoader.API
{
    /// <summary>一张已加载的地图，生命周期是从打开到关闭的这一段；切图后旧实例失效，回调随之停止。</summary>
    public sealed class GameMap : GameInstance<Map2d>
    {
        // ── 事件（处理函数的 sender 是这个实例）────────────────────────────────

        internal GameCallbackChannel<MapClosedEventArgs> closedChannel;

        /// <summary>该地图实例关闭完成后触发。</summary>
        public event EventHandler<MapClosedEventArgs> Closed
        {
            add => Subscribe(ref closedChannel, value, "GameMap.Closed");
            remove => closedChannel?.Remove(value);
        }

        internal GameCallbackChannel<MapActionInitializedEventArgs> actionInitializedChannel;

        /// <summary>该地图实例的动作逻辑初始化完成后触发。</summary>
        public event EventHandler<MapActionInitializedEventArgs> ActionInitialized
        {
            add => Subscribe(ref actionInitializedChannel, value, "GameMap.ActionInitialized");
            remove => actionInitializedChannel?.Remove(value);
        }

        internal GameCallbackChannel<MapActionClosedEventArgs> actionClosedChannel;

        /// <summary>该地图实例的动作逻辑关闭完成后触发。</summary>
        public event EventHandler<MapActionClosedEventArgs> ActionClosed
        {
            add => Subscribe(ref actionClosedChannel, value, "GameMap.ActionClosed");
            remove => actionClosedChannel?.Remove(value);
        }

        static readonly InstanceTable<Map2d, GameMap> Table = new();

        readonly int openedAtGameFrame;

        GameMap(Map2d map) : base(map)
        {
            openedAtGameFrame = XX.IN.totalframe;
        }

        internal static GameMap Wrap(Map2d native) => Table.Get(native, static n => new GameMap(n));

        /// <summary>已经建过包装器就返回它，没建过返回 <c>null</c>。地图关闭回调用它，避免为一张已经没了的图新建包装器。</summary>
        internal static GameMap Peek(Map2d native) => Table.Peek(native);

        internal static void Invalidate(Map2d native) => Table.Invalidate(native);

        internal static void SweepMaps() => Table.Sweep();

        /// <summary>用游戏自己的关闭标记，比"是不是 curMap"更准确——子地图本来就不是 curMap。</summary>
        private protected override bool IsNativeAlive => !native.closed;

        private protected override string Describe() => $"GameMap({Key})";

        /// <summary>获取该地图实例的唯一键名。实例失效后仍可读。</summary>
        public string Key => native.key;

        /// <summary>获取该地图累计运行的游戏时间（秒），基于游戏帧计数而非墙上时间，暂停/读档/演出期间不走。</summary>
        public float Time
        {
            get
            {
                ThrowIfInvalid();
                int elapsed = XX.IN.totalframe - openedAtGameFrame;
                return elapsed <= 0 ? 0f : elapsed / 60f;
            }
        }

        /// <summary>获取该地图中的移动对象数量。</summary>
        public int MoverCount => Read(static m => m.count_movers);

        /// <summary>获取该地图中的玩家对象数量。</summary>
        public int PlayerCount => Read(static m => m.count_players);

        /// <summary>判断该地图是否处于黑暗区域。</summary>
        public bool IsDark => Read(static m => M2DBase.Instance?.map_dark_area ?? false);

        /// <summary>获取该地图的显示标题；没有标题时为 <c>null</c>。</summary>
        public string Title => Read(static m => M2DBase.Instance?.getMapTitle(m));

        /// <summary>把当前鼠标位置转换为该地图的坐标。</summary>
        public GameVector2 MousePosition => Read(static m =>
        {
            M2DBase instance = M2DBase.Instance;
            return instance == null ? GameVector2.Zero : (GameVector2)instance.getMousePosToMapPos();
        });

        /// <summary>判断该地图中的指定矩形是否位于摄像机可见范围内；<paramref name="marginPixels"/> 把判定范围向外扩一圈。</summary>
        public bool IsInCamera(float x, float y, float width, float height, float marginPixels = 0)
            => Read(m => m.isinCamera(x, y, width, height, marginPixels));

        /// <summary>按名字从该地图取出角色实例（若实际是玩家/敌人会给出对应的具体子类）；找不到返回 <c>null</c>。</summary>
        public GameCharacter FindCharacter(string key) => GameCharacter.Wrap(FindMover(key) as M2Attackable);

        /// <summary>按名字从该地图取出敌人实例；名字对应的不是敌人时返回 <c>null</c>。</summary>
        public GameEnemy FindEnemy(string key) => FindMover(key) is nel.NelEnemy enemy ? GameEnemy.Wrap(enemy) : null;

        /// <summary>该地图是否有这个名字的锚点（标签点）。查不到是正常分支，不写游戏日志。</summary>
        public bool HasAnchor(string anchorKey)
            => Read(m => !string.IsNullOrEmpty(anchorKey) && m.getLabelPoint(anchorKey) != null);

        /// <summary>整张地图重载贴图与网格，返回是否执行成功。用于事件里的"刷新当前地图"。</summary>
        public bool Refresh() => Act(static m => m.reloadWholePxls());

        /// <summary>该地图是否存在这个名字的图层。</summary>
        public bool HasLayer(string layerKey)
            => Read(m => !string.IsNullOrEmpty(layerKey) && m.getLayer(layerKey) != null);

        /// <summary>重新打开（加载）指定图层，返回是否成功；图层不存在时返回 <c>false</c> 而不抛异常。</summary>
        public bool LoadLayer(string layerKey) => Act(m =>
        {
            M2MapLayer layer = string.IsNullOrEmpty(layerKey) ? null : m.getLayer(layerKey);
            if (layer == null)
            {
                return false;
            }

            layer.reopen();
            return true;
        });

        /// <summary>开关一个具名锚点（标签点），返回是否找到并切换成功。</summary>
        public bool SetAnchorActive(string anchorKey, bool active) => Act(m =>
        {
            M2LabelPoint point = string.IsNullOrEmpty(anchorKey) ? null : m.getLabelPoint(anchorKey);
            if (point == null)
            {
                return false;
            }

            if (active)
            {
                point.activate();
            }
            else
            {
                point.deactivate();
            }

            return true;
        });

        /// <summary>开关地图的黑暗区域状态，返回是否执行成功。读取见 <see cref="IsDark"/>。</summary>
        public bool SetDark(bool enabled) => Act(_ =>
        {
            M2DBase m2d = M2DBase.Instance;
            if (m2d == null)
            {
                return false;
            }

#if AIC_030_OR_GREATER
            // 0.30 起黑暗区域是 0~1 的强度；原版 DARK_ACTIVATE / DARK_DEACTIVATE 指令写的就是 1 / 0。
            m2d.map_dark_area_level = enabled ? 1f : 0f;
#else
            m2d.map_dark_area = enabled;
#endif
            return true;
        });

        /// <summary>no_error: true——查不到是正常分支，不该让游戏往日志里写错误。</summary>
        M2Mover FindMover(string key, [System.Runtime.CompilerServices.CallerMemberName] string member = "")
            => Read(m => string.IsNullOrEmpty(key) ? null : m.getMoverByName(key, true), null, member);
    }
}
