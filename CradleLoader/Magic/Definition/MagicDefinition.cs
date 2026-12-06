using System;
using System.Reflection;

namespace CradleLoader.Magic.Definitions
{
    /// <summary>
    /// 一种自定义魔法的静态描述：字符串 Id、基本数值、自定义静态属性、图标，以及每次施法创建回调的工厂。
    /// 没有逐 Tick 回调，运行期行为全部由 <see cref="CreateCallback"/> 返回的 Task 决定。
    /// </summary>
    public sealed class MagicDefinition
    {
        private readonly Func<MagicTaskCallback> callbackFactory;

        internal MagicDefinition(
            string id,
            string name,
            string description,
            int mpCost,
            float castTime,
            float mpCrystalizeRatio,
            float neutralCrystalizeRatio,
            float prepareTime,
            float manaDrainLock,
            int projectilePower,
            float shotgunRatio,
            float superArmorTiredTime,
            MagicPropertySet properties,
            Assembly providerAssembly,
            Func<MagicTaskCallback> callbackFactory,
            Func<XX.MImage> iconImage)
        {
            Id = id;
            Name = name;
            Description = description;
            MpCost = mpCost;
            CastTime = castTime;
            MpCrystalizeRatio = mpCrystalizeRatio;
            NeutralCrystalizeRatio = neutralCrystalizeRatio;
            PrepareTime = prepareTime;
            ManaDrainLock = manaDrainLock;
            ProjectilePower = projectilePower;
            ShotgunRatio = shotgunRatio;
            SuperArmorTiredTime = superArmorTiredTime;
            Properties = properties;
            ProviderAssembly = providerAssembly;
            this.callbackFactory = callbackFactory;
            IconImage = iconImage;
        }

        /// <summary>稳定字符串 Id，例如 <c>mymod.fireball</c>。数字 MGKIND 由 CradleLoader.Magic 分配并持久化。</summary>
        public string Id { get; }

        /// <summary>显示名：纯文本，或 <c>&amp;&amp;key</c> 形式的本地化键。未设置时为空串，不为 null。</summary>
        public string Name { get; }

        /// <summary>说明文本，格式同 <see cref="Name"/>。未设置时为空串，不为 null。</summary>
        public string Description { get; }

        /// <summary>施法消耗的 MP。</summary>
        public int MpCost { get; }

        /// <summary>咏唱时间，单位是帧。</summary>
        public float CastTime { get; }

        /// <summary>花掉的 MP 中散成魔力的比例，0 到 1。</summary>
        public float MpCrystalizeRatio { get; }

        /// <summary>散出的魔力中玩家也能吸回的比例，0 到 1。</summary>
        public float NeutralCrystalizeRatio { get; }

        /// <summary>开始施法到咏唱条开始涨的帧数。</summary>
        public float PrepareTime { get; }

        /// <summary>施法后玩家不能吸魔力的帧数。</summary>
        public float ManaDrainLock { get; }

        /// <summary>投射物相撞时的力量：大的打破小的，相等则两个都破。</summary>
        public int ProjectilePower { get; }

        /// <summary>Shotgun 技能提前发射时，伤害为基础伤害的这个倍数。</summary>
        public float ShotgunRatio { get; }

        /// <summary>命中霸体敌人时让它僵直的帧数。</summary>
        public float SuperArmorTiredTime { get; }

        /// <summary>自定义静态属性表，按 <c>.cmagic</c> 的行顺序排列。</summary>
        public MagicPropertySet Properties { get; }

        /// <summary>定义所属的模组程序集，资源解析与错误归因以它为准。</summary>
        public Assembly ProviderAssembly { get; }

        /// <summary>图标图片的工厂，未设置时为 null。</summary>
        public Func<XX.MImage> IconImage { get; }

        /// <summary>
        /// 创建一个新的 code-behind 实例并取出它的回调。每次施法调用一次，因此并发施法的实例字段互不影响。
        /// 工厂返回 null 时抛 <see cref="InvalidOperationException"/>。
        /// </summary>
        internal MagicTaskCallback CreateCallback()
        {
            MagicTaskCallback callback = callbackFactory();
            if (callback == null)
            {
                throw new InvalidOperationException(
                    "The behaviour factory of magic '" + Id + "' returned no callback.");
            }

            return callback;
        }

        public override string ToString() => "MagicDefinition(" + Id + ")";
    }
}
