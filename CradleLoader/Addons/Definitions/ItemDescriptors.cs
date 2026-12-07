using System;
using System.Text;
using CradleLoader.Addons.Authoring;

namespace CradleLoader.Addons.Definitions
{
    /// <summary>内容的来源。</summary>
    public enum ContentOrigin
    {
        /// <summary>自定义内容，即模组用 Addons 定义的。</summary>
        Addon,
        /// <summary>原版内容，即游戏自带的，以只读镜像的形式出现。</summary>
        Native,
    }

    /// <summary>统一物品查询面；自定义定义和原版只读镜像都实现此契约。</summary>
    public interface IItemDescriptor
    {
        /// <summary>物品的 id。</summary>
        string Id { get; }

        /// <summary>物品的来源，见 <see cref="ContentOrigin"/>。</summary>
        ContentOrigin Origin { get; }

        /// <summary>物品的名字（文字或文案键）。</summary>
        string NameKey { get; }

        /// <summary>物品的说明（文字或文案键）。</summary>
        string DescriptionKey { get; }

        /// <summary>物品的图标，见 <see cref="ItemDefinition.Icon"/>。</summary>
        string Icon { get; }

        /// <summary>物品的售价。</summary>
        int Price { get; }

        /// <summary>物品一格最多能叠的个数。</summary>
        int StackLimit { get; }

        /// <summary>物品的分类，即原版 <c>NelItem.CATEG</c> 的标志名，多个用 <c>|</c> 连。</summary>
        string Category { get; }

        /// <summary>原版物品的 key；自定义物品为 null。</summary>
        string NativeKey { get; }

        /// <summary>是否只读；原版镜像为 true。</summary>
        bool IsReadOnly { get; }

        /// <summary>是否是虚拟物品（原版没有这件物品，只为原版技能书补的占位）。</summary>
        bool IsVirtual { get; }
    }

    /// <summary>Adapter 从游戏目录建立的快照；不持有任何原版对象引用。</summary>
    public sealed class NativeItemDescriptor : IItemDescriptor
    {
        /// <summary>创建原版物品的只读镜像。</summary>
        public NativeItemDescriptor(
            string id,
            string nativeKey,
            string name,
            string description,
            string icon,
            int price,
            int stackLimit,
            string category,
            bool isVirtual = false)
        {
            if (!AddonIdentifier.IsValidId(id))
            {
                throw new ArgumentException("Invalid native item id '" + id + "'.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(nativeKey))
            {
                throw new ArgumentException("A native item key is required.", nameof(nativeKey));
            }

            Id = id;
            NativeKey = nativeKey;
            NameKey = name ?? string.Empty;
            DescriptionKey = description ?? string.Empty;
            Icon = icon ?? string.Empty;
            Price = Math.Max(0, price);
            StackLimit = Math.Max(1, stackLimit);
            Category = category ?? string.Empty;
            IsVirtual = isVirtual;
        }

        /// <summary>物品的 id，由 <see cref="NativeItemId"/> 生成。</summary>
        public string Id { get; }

        /// <summary>物品的来源，恒为 <see cref="ContentOrigin.Native"/>。</summary>
        public ContentOrigin Origin => ContentOrigin.Native;

        /// <summary>原版物品的名字（文字或文案键）。</summary>
        public string NameKey { get; }

        /// <summary>原版物品的说明文字，取不到时为空串。</summary>
        public string DescriptionKey { get; }

        /// <summary>物品的图标，原版物品图标编号的数字串。</summary>
        public string Icon { get; }

        /// <summary>物品的售价，不小于 0。</summary>
        public int Price { get; }

        /// <summary>物品一格最多能叠的个数，不小于 1。</summary>
        public int StackLimit { get; }

        /// <summary>物品的分类，即原版 <c>NelItem.CATEG</c> 的标志名。</summary>
        public string Category { get; }

        /// <summary>原版物品的 key，构造时不能为空白。</summary>
        public string NativeKey { get; }

        /// <summary>原版镜像只读，恒为 true。</summary>
        public bool IsReadOnly => true;

        /// <summary>这个镜像是否是虚拟物品，见 <see cref="IItemDescriptor.IsVirtual"/>。</summary>
        public bool IsVirtual { get; }
    }

    /// <summary>把任意原版 key 映射为合法、确定且不依赖数值 ID 的 Addons ID。</summary>
    public static class NativeItemId
    {
        /// <summary>把原版 key 映射成合法、确定、不依赖数值 ID 的 Addons id，形如 <c>native.aic/item/xxx</c>。</summary>
        public static string FromKey(string nativeKey, string gameNamespace = "aic")
        {
            if (string.IsNullOrWhiteSpace(nativeKey))
            {
                throw new ArgumentException("A native item key is required.", nameof(nativeKey));
            }

            if (string.IsNullOrWhiteSpace(gameNamespace))
            {
                throw new ArgumentException("A game namespace is required.", nameof(gameNamespace));
            }

            string normalizedNamespace = Normalize(gameNamespace, out bool namespaceChanged);
            string normalizedKey = Normalize(nativeKey, out bool keyChanged);
            if (namespaceChanged || keyChanged)
            {
                // 规范化是有损的，附加散列保证不同的原版 key 不会塌缩成同一个 id。
                normalizedKey += "_" + StableHash.Of(nativeKey);
            }

            return "native." + normalizedNamespace + "/item/" + normalizedKey;
        }

        private static string Normalize(string value, out bool changed)
        {
            var result = new StringBuilder(value.Length);
            changed = false;
            foreach (char source in value)
            {
                char character = char.ToLowerInvariant(source);
                if ((character >= 'a' && character <= 'z') ||
                    (character >= '0' && character <= '9'))
                {
                    result.Append(character);
                }
                else
                {
                    if (result.Length > 0 && result[result.Length - 1] != '_')
                    {
                        result.Append('_');
                    }
                    changed = true;
                }

                if (character != source)
                {
                    changed = true;
                }
            }

            string normalized = result.ToString().Trim('_');
            return string.IsNullOrEmpty(normalized) ? "unknown" : normalized;
        }
    }
}
