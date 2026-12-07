using System;
using CradleLoader.Addons.Authoring;

namespace CradleLoader.Addons.Definitions
{
    /// <summary>插件的统一查询面；自定义插件（<see cref="PluginDefinition"/>）和原版只读镜像（<see cref="NativePluginDescriptor"/>）都实现此契约。</summary>
    public interface IPluginDescriptor
    {
        /// <summary>插件的 id。</summary>
        string Id { get; }
        /// <summary>所属物品的 id。</summary>
        string ItemId { get; }
        /// <summary>插件的来源，见 <see cref="ContentOrigin"/>。</summary>
        ContentOrigin Origin { get; }
        /// <summary>插件的名字（文字或文案键）。</summary>
        string TitleKey { get; }
        /// <summary>插件的说明（文字或文案键）。</summary>
        string DescriptionKey { get; }
        /// <summary>插件图标的帧名。</summary>
        string Icon { get; }
        /// <summary>装上要占的插槽数。</summary>
        int Cost { get; }
        /// <summary>原版插件的 key；自定义插件为 null。</summary>
        string NativeKey { get; }
        /// <summary>是否只读；原版镜像为 true。</summary>
        bool IsReadOnly { get; }
    }

    /// <summary>技能的统一查询面；自定义技能（<see cref="SkillDefinition"/>）和原版只读镜像（<see cref="NativeSkillDescriptor"/>）都实现此契约。</summary>
    public interface ISkillDescriptor
    {
        /// <summary>技能的 id。</summary>
        string Id { get; }
        /// <summary>所属物品的 id。</summary>
        string ItemId { get; }
        /// <summary>技能的来源，见 <see cref="ContentOrigin"/>。</summary>
        ContentOrigin Origin { get; }
        /// <summary>技能的名字（文字或文案键）。</summary>
        string TitleKey { get; }
        /// <summary>技能的说明（文字或文案键）。</summary>
        string DescriptionKey { get; }
        /// <summary>技能的图标，见 <see cref="SkillDefinition.Icon"/>。</summary>
        string Icon { get; }
        /// <summary>什么时候学会，见 <see cref="AddonSkillUnlockPolicy"/>。</summary>
        AddonSkillUnlockPolicy Unlock { get; }
        /// <summary>原版技能的 key；自定义技能为 null。</summary>
        string NativeKey { get; }
        /// <summary>是否只读；原版镜像为 true。</summary>
        bool IsReadOnly { get; }
    }

    /// <summary>原版插件的只读镜像，由 Adapter 从游戏目录建立，不持有原版对象。</summary>
    public sealed class NativePluginDescriptor : IPluginDescriptor
    {
        /// <summary>创建原版插件的只读镜像。</summary>
        public NativePluginDescriptor(string id, string itemId, string nativeKey, string title, string description, string icon, int cost)
        {
            Id = NativeFacetId.Require(id, nameof(id));
            ItemId = NativeFacetId.Require(itemId, nameof(itemId));
            NativeKey = nativeKey ?? throw new ArgumentNullException(nameof(nativeKey));
            TitleKey = title ?? string.Empty;
            DescriptionKey = description ?? string.Empty;
            Icon = icon ?? string.Empty;
            Cost = Math.Max(0, cost);
        }
        /// <summary>插件的 id，由 <see cref="NativeFacetId.Plugin"/> 生成。</summary>
        public string Id { get; }
        /// <summary>所属物品的 Addons id（由原版物品 key 映射，见 <see cref="NativeItemId"/>）。</summary>
        public string ItemId { get; }
        /// <summary>插件的来源，原版插件恒为 <see cref="ContentOrigin.Native"/>。</summary>
        public ContentOrigin Origin => ContentOrigin.Native;
        /// <summary>原版插件的名字（文字）。</summary>
        public string TitleKey { get; }
        /// <summary>原版插件的说明文字。</summary>
        public string DescriptionKey { get; }
        /// <summary>插件图标，镜像时传入的是原版插件的 key。</summary>
        public string Icon { get; }
        /// <summary>装上要占的插槽数。</summary>
        public int Cost { get; }
        /// <summary>原版插件的 key。</summary>
        public string NativeKey { get; }
        /// <summary>原版镜像只读，恒为 true。</summary>
        public bool IsReadOnly => true;
    }

    /// <summary>原版技能的只读镜像，由 Adapter 从游戏目录建立，不持有原版对象。</summary>
    public sealed class NativeSkillDescriptor : ISkillDescriptor
    {
        /// <summary>创建原版技能的只读镜像。</summary>
        public NativeSkillDescriptor(string id, string itemId, string nativeKey, string title, string description, string icon)
        {
            Id = NativeFacetId.Require(id, nameof(id));
            ItemId = NativeFacetId.Require(itemId, nameof(itemId));
            NativeKey = nativeKey ?? throw new ArgumentNullException(nameof(nativeKey));
            TitleKey = title ?? string.Empty;
            DescriptionKey = description ?? string.Empty;
            Icon = icon ?? string.Empty;
        }
        /// <summary>技能的 id，由 <see cref="NativeFacetId.Skill"/> 生成。</summary>
        public string Id { get; }
        /// <summary>技能书物品的 Addons id（由原版物品 key 映射，见 <see cref="NativeItemId"/>）。</summary>
        public string ItemId { get; }
        /// <summary>技能的来源，原版技能恒为 <see cref="ContentOrigin.Native"/>。</summary>
        public ContentOrigin Origin => ContentOrigin.Native;
        /// <summary>原版技能的名字（文字）。</summary>
        public string TitleKey { get; }
        /// <summary>原版技能的说明文字。</summary>
        public string DescriptionKey { get; }
        /// <summary>技能书的图标，原版物品图标编号的数字串；原版没有这本技能书物品时为空串。</summary>
        public string Icon { get; }
        /// <summary>原版技能的解锁方式，恒为 <see cref="AddonSkillUnlockPolicy.External"/>。</summary>
        public AddonSkillUnlockPolicy Unlock => AddonSkillUnlockPolicy.External;
        /// <summary>原版技能的 key。</summary>
        public string NativeKey { get; }
        /// <summary>原版镜像只读，恒为 true。</summary>
        public bool IsReadOnly => true;
    }

    /// <summary>把原版 key 映射为 Facet 的 Addons id：沿用物品 id 的命名空间，只替换中间的类别段。</summary>
    public static class NativeFacetId
    {
        private const string ItemSegment = "/item/";

        /// <summary>原版插件的 key 对应的 Addons id，形如 <c>native.aic/plugin/...</c>。</summary>
        public static string Plugin(string nativeKey) => FromKey("plugin", nativeKey);

        /// <summary>原版技能的 key 对应的 Addons id，形如 <c>native.aic/skill/...</c>。</summary>
        public static string Skill(string nativeKey) => FromKey("skill", nativeKey);

        internal static string Require(string id, string parameter) => AddonIdentifier.IsValidId(id)
            ? id
            : throw new ArgumentException("Invalid Addons id '" + id + "'.", parameter);

        private static string FromKey(string kind, string nativeKey)
        {
            string itemId = NativeItemId.FromKey(nativeKey);
            int marker = itemId.IndexOf(ItemSegment, StringComparison.Ordinal);
            return itemId.Substring(0, marker) + "/" + kind + "/" +
                itemId.Substring(marker + ItemSegment.Length);
        }
    }
}
