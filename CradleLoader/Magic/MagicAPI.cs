using nel;
using CradleLoader.Magic.Definitions;
using CradleLoader.Magic.Game;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic
{
    /// <summary>
    /// CradleLoader.Magic 的公开门面：查注册结果、授予和收回自定义魔法、登记精灵表动画。
    /// 魔法本身的注册不走这里，而是由生成的 <c>.cmagic.g.cs</c> 上的提供器特性完成（注册必须早于读档）。
    /// </summary>
    public static class MagicAPI
    {
        /// <summary>登记一个精灵表动画，见 <see cref="MagicAnimationSpec"/>；同一 id 再次登记时后登记的覆盖前一个并记警告。应在施法前调用，一般放在模组启动时。</summary>
        public static void RegisterAnimation(string animationId, MagicAnimationSpec spec) =>
            MagicAnimations.Register(animationId, spec);

        /// <summary>这个 Id 是否注册成功。注册失败的魔法返回 false。</summary>
        public static bool IsRegistered(string magicId) => MagicRegistry.TryGet(magicId, out _);

        /// <summary>取注册好的静态定义；未注册返回 <c>null</c>。</summary>
        public static MagicDefinition GetDefinition(string magicId) =>
            MagicRegistry.TryGet(magicId, out MagicRegistration registration) ? registration.Definition : null;

        /// <summary>
        /// 分配到的数字 <c>MGKIND</c>，未注册返回 0。分配后持久化，存档里存的就是它。
        /// </summary>
        public static int GetNumericId(string magicId) =>
            MagicRegistry.TryGet(magicId, out MagicRegistration registration) ? (int)registration.Kind : 0;

        /// <summary>玩家是否已学会这个自定义魔法。玩家不在场或魔法未注册时返回 false。</summary>
        public static bool IsGranted(string magicId)
        {
            if (!MagicRegistry.TryGet(magicId, out MagicRegistration registration))
            {
                return false;
            }

            MagicSelector selector = ResolveSelector();
            // isObtained 是"已学会"；isAssigned 只表示"在魔法槽里"，学会了但没放进槽的会被当成没学会。
            return selector != null && selector.isObtained(registration.Kind);
        }

        /// <summary>
        /// 授予玩家这个自定义魔法（即原版的"学会"）。玩家不在场或魔法未注册时返回 false。
        /// 首次授予后等级为 <paramref name="maxGrade"/>；已学会时再次调用，等级按原版规则加 1，且不低于 <paramref name="maxGrade"/>。
        /// 注册后不会自动解锁，需要显式调用。
        /// </summary>
        public static bool Grant(string magicId, int maxGrade = 0)
        {
            if (!MagicRegistry.TryGet(magicId, out MagicRegistration registration))
            {
                MagicLog.Warn("Cannot grant '" + magicId + "': no such registered magic.");
                return false;
            }

            MagicSelector selector = ResolveSelector();
            if (selector == null)
            {
                return false;
            }

            // setObtainFlag 查不到 MKind 时什么都不做，所以先确保 MKind 已注入。
            MagicKindInjector.Inject();

            // 首次授予时原版固定给 grade 0、忽略 max_grade，第二次调用才把等级提到 maxGrade。
            bool wasObtained = selector.isObtained(registration.Kind);
            selector.setObtainFlag(registration.Kind, maxGrade);
            if (!wasObtained && maxGrade > 0)
            {
                selector.setObtainFlag(registration.Kind, maxGrade);
            }
            return true;
        }

        /// <summary>收回这个自定义魔法。魔法未注册或玩家不在场时返回 false。</summary>
        public static bool Revoke(string magicId)
        {
            if (!MagicRegistry.TryGet(magicId, out MagicRegistration registration))
            {
                return false;
            }

            MagicSelector selector = ResolveSelector();
            if (selector == null)
            {
                return false;
            }

            // 原版用负的 max_grade 表示"移除"，见 MagicSelector.setObtainFlag。
            selector.setObtainFlag(registration.Kind, -1);
            return true;
        }

        private static MagicSelector ResolveSelector()
        {
            PR player = CLAPI.Game.World.CurrentPlayer;
            return player?.Skill?.MagicSel;
        }
    }
}
