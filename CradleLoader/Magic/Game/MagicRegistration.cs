using nel;
using CradleLoader.Magic.Definitions;

namespace CradleLoader.Magic.Game
{
    /// <summary>
    /// Vanilla-side registration of one custom magic kind: definition, numeric kind, <see cref="EnumName"/> and Notifier template.
    /// Kept in one record so no magic ends up "half registered" from separate registrations (selectable without a holder, or with a holder but skipped on save load).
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

        /// <summary>Uppercase name used by <c>FEnum&lt;MGKIND&gt;</c> for two-way parsing, e.g. <c>MYMOD_FIREBALL</c>.</summary>
        internal string EnumName { get; }

        /// <summary>
        /// Explicit Notifier template. <c>MagicNotifiearData</c> is sealed when <c>MGContainer</c> is constructed and only knows the vanilla kinds,
        /// so custom magic uses the <c>GetForCaster(Mg, template)</c> overload. The template holds one empty hit that does not draw or touch walls and other objects:
        /// vanilla <c>MagicItem.getAimInitPos</c> reads <c>_0</c> when <c>Mn</c> is not null.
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
