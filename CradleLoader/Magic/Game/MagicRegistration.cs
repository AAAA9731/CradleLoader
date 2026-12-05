using nel;
using CradleLoader.Magic.Definitions;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// 一种自定义魔法在原版侧的登记信息：定义、数字 kind、<see cref="EnumName"/> 和 Notifier 模板。
    /// 集中在一条记录里，避免各部分分散登记后出现"注册了一半"的魔法（能选中却没有 holder，或有 holder 却读档时被跳过）。
    /// </summary>
    internal sealed class MagicRegistration
    {
        internal MagicRegistration(MagicDefinition definition, MGKIND kind, string enumName)
        {
            Definition = definition;
            Kind = kind;
            EnumName = enumName;
            NotifierTemplate = CreateNotifierTemplate();
        }

        internal MagicDefinition Definition { get; }

        internal MGKIND Kind { get; }

        /// <summary>供 <c>FEnum&lt;MGKIND&gt;</c> 双向解析用的大写名字，例如 <c>MYMOD_FIREBALL</c>。</summary>
        internal string EnumName { get; }

        /// <summary>
        /// 显式 Notifier 模板。<c>MagicNotifiearData</c> 在 <c>MGContainer</c> 构造时就已封板，只认原版的几种 kind，
        /// 所以自定义魔法要用 <c>GetForCaster(Mg, 模板)</c> 这个重载。模板里有一个不绘制、不碰墙和其它物体的空 hit：
        /// 原版 <c>MagicItem.getAimInitPos</c> 在 <c>Mn</c> 非空时会读 <c>_0</c>。
        /// </summary>
        internal MagicNotifiear NotifierTemplate { get; }

        private static MagicNotifiear CreateNotifierTemplate()
        {
            var template = new MagicNotifiear(1);
            template.AddHit(new MagicNotifiear.MnHit
            {
                no_draw = true,
                wall_hit = false,
                other_hit = false,
                len = 0f,
                maxt = -1f,
                need_fine = false,
            });
            return template;
        }
    }
}
