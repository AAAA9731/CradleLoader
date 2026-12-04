using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CradleLoader.Addons.Authoring
{
    public abstract class AddonDefinitionDocument
    {
        public int Version { get; set; } = AddonFormatVersion.Current;

        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// 开着时生成代码让同名 partial 类实现对应的 Behavior 接口并登记，转调作者在
        /// <c>X.citem.cs</c> 这类文件里写的 <see cref="CallbackName"/> 方法。
        /// </summary>
        public bool HasCallback { get; set; }

        /// <summary>回调方法名，也是文件里记开关的属性名：OnUse、OnEquip、OnEnable。</summary>
        public abstract string CallbackName { get; }

        public abstract AddonDocumentKind Kind { get; }

        protected static XElement ParseRoot(string xml, string expectedName)
        {
            try
            {
                XDocument document = XDocument.Parse(xml ?? string.Empty, LoadOptions.None);
                XElement root = document.Root;
                if (root == null || !string.Equals(root.Name.LocalName, expectedName, StringComparison.Ordinal))
                {
                    throw new AddonFormatException("Expected <" + expectedName + "> as the document root.");
                }

                int version = IntAttribute(root, "Version", required: true, fallback: 0);
                if (version < 1 || version > AddonFormatVersion.Current)
                {
                    throw new AddonFormatException(
                        "Unsupported " + expectedName + " format version " + version + ".");
                }

                return root;
            }
            catch (AddonFormatException)
            {
                throw;
            }
            catch (Exception ex) when (ex is XmlException || ex is InvalidOperationException)
            {
                throw new AddonFormatException("Invalid " + expectedName + " XML: " + ex.Message, ex);
            }
        }

        protected static string Attribute(XElement element, string name, string fallback = "") =>
            element.Attribute(name)?.Value ?? fallback;

        protected static int IntAttribute(
            XElement element,
            string name,
            bool required,
            int fallback)
        {
            XAttribute attribute = element.Attribute(name);
            if (attribute == null)
            {
                if (required)
                {
                    throw new AddonFormatException(
                        "Missing attribute '" + name + "' on <" + element.Name.LocalName + ">.");
                }

                return fallback;
            }

            if (!int.TryParse(attribute.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
            {
                throw new AddonFormatException(
                    "Attribute '" + name + "' on <" + element.Name.LocalName + "> must be an integer.");
            }

            return value;
        }

        protected static bool BoolAttribute(XElement element, string name)
        {
            string text = Attribute(element, name, string.Empty);
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            if (!bool.TryParse(text, out bool value))
            {
                throw new AddonFormatException(
                    "Attribute '" + name + "' on <" + element.Name.LocalName + "> must be true or false.");
            }

            return value;
        }

        protected static TEnum EnumAttribute<TEnum>(XElement element, string name, TEnum fallback)
            where TEnum : struct
        {
            string text = Attribute(element, name, string.Empty);
            if (string.IsNullOrEmpty(text))
            {
                return fallback;
            }

            if (!Enum.TryParse(text, ignoreCase: false, out TEnum value) || !Enum.IsDefined(typeof(TEnum), value))
            {
                throw new AddonFormatException(
                    "Attribute '" + name + "' on <" + element.Name.LocalName + "> has an unknown value '" + text + "'.");
            }

            return value;
        }

        protected static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var text = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    text.Append(c).Append(value[++i]);
                    continue;
                }

                // XML 1.0 不允许的字符（\v、\f、\x01、落单的代理项……）写进去下次就读不出来，丢掉。
                if (!System.Xml.XmlConvert.IsXmlChar(c))
                {
                    continue;
                }

                switch (c)
                {
                    case '&': text.Append("&amp;"); break;
                    case '<': text.Append("&lt;"); break;
                    case '>': text.Append("&gt;"); break;
                    case '"': text.Append("&quot;"); break;
                    case '\r': text.Append("&#xD;"); break;
                    case '\n': text.Append("&#xA;"); break;
                    case '\t': text.Append("&#x9;"); break;
                    default: text.Append(c); break;
                }
            }

            return text.ToString();
        }

        protected static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

        protected static string Bool(bool value) => value ? "true" : "false";

        /// <summary>
        /// 单元素文档：按给定顺序写出属性。三种定义文档的差别只有根元素名和属性表，
        /// 所以拼接规则只在这里实现一次。
        /// </summary>
        protected static string SingleElementDocument(
            string rootElementName,
            IEnumerable<KeyValuePair<string, string>> attributes)
        {
            var text = new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<");
            text.Append(rootElementName);
            foreach (KeyValuePair<string, string> attribute in attributes)
            {
                text.Append(' ').Append(attribute.Key).Append("=\"").Append(Escape(attribute.Value)).Append('"');
            }

            return text.Append(" />\r\n").ToString();
        }

        protected static KeyValuePair<string, string> Attr(string name, string value) =>
            new KeyValuePair<string, string>(name, value);
    }

    public sealed class ItemDefinitionDocument : AddonDefinitionDocument
    {
        public const string RootElementName = "CItem";

        public override AddonDocumentKind Kind => AddonDocumentKind.Item;

        public override string CallbackName => "OnUse";

        /// <summary>显示的名字：直接写文字，或写 <c>&amp;&amp;key</c> 查文案表。</summary>
        public string NameKey { get; set; } = string.Empty;

        public string DescriptionKey { get; set; } = string.Empty;

        /// <summary>原版物品图标编号（<c>MTR.AItemIcon</c> 的下标）；空串时原版按分类选。</summary>
        public string Icon { get; set; } = string.Empty;

        /// <summary>见 <see cref="AddonColor"/>。</summary>
        public string Color { get; set; } = string.Empty;

        public int Price { get; set; }

        public int StackLimit { get; set; } = 1;

        public string Category { get; set; } = "Other";

        public static ItemDefinitionDocument CreateTemplate() => new ItemDefinitionDocument
        {
            Id = "local.item",
            NameKey = "New Item",
        };

        public static ItemDefinitionDocument Parse(string xml)
        {
            XElement root = ParseRoot(xml, RootElementName);
            return new ItemDefinitionDocument
            {
                Version = IntAttribute(root, "Version", true, 1),
                Id = Attribute(root, "Id"),
                NameKey = Attribute(root, "NameKey"),
                DescriptionKey = Attribute(root, "DescriptionKey"),
                Icon = Attribute(root, "Icon"),
                Color = Attribute(root, "Color"),
                Price = IntAttribute(root, "Price", false, 0),
                StackLimit = IntAttribute(root, "StackLimit", false, 1),
                Category = Attribute(root, "Category", "Other"),
                HasCallback = BoolAttribute(root, "OnUse"),
            };
        }

        public string ToXml() => SingleElementDocument(RootElementName, new[]
        {
            Attr("Version", Int(Version)),
            Attr("Id", Id),
            Attr("NameKey", NameKey),
            Attr("DescriptionKey", DescriptionKey),
            Attr("Icon", Icon),
            Attr("Color", Color),
            Attr("Price", Int(Price)),
            Attr("StackLimit", Int(StackLimit)),
            Attr("Category", Category),
            Attr("OnUse", Bool(HasCallback)),
        });
    }

    public sealed class PluginDefinitionDocument : AddonDefinitionDocument
    {
        public const string RootElementName = "CPlugin";

        public override AddonDocumentKind Kind => AddonDocumentKind.Plugin;

        public override string CallbackName => "OnEquip";

        public string ItemId { get; set; } = string.Empty;

        public string TitleKey { get; set; } = string.Empty;

        public string DescriptionKey { get; set; } = string.Empty;

        public string Icon { get; set; } = string.Empty;

        public int Cost { get; set; } = 1;

        public static PluginDefinitionDocument CreateTemplate() => new PluginDefinitionDocument
        {
            Id = "local.plugin",
            TitleKey = "New Plugin",
        };

        public static PluginDefinitionDocument Parse(string xml)
        {
            XElement root = ParseRoot(xml, RootElementName);
            return new PluginDefinitionDocument
            {
                Version = IntAttribute(root, "Version", true, 1),
                Id = Attribute(root, "Id"),
                ItemId = Attribute(root, "ItemId"),
                TitleKey = Attribute(root, "TitleKey"),
                DescriptionKey = Attribute(root, "DescriptionKey"),
                Icon = Attribute(root, "Icon"),
                Cost = IntAttribute(root, "Cost", false, 1),
                HasCallback = BoolAttribute(root, "OnEquip"),
            };
        }

        public string ToXml() => SingleElementDocument(RootElementName, new[]
        {
            Attr("Version", Int(Version)),
            Attr("Id", Id),
            Attr("ItemId", ItemId),
            Attr("TitleKey", TitleKey),
            Attr("DescriptionKey", DescriptionKey),
            Attr("Icon", Icon),
            Attr("Cost", Int(Cost)),
            Attr("OnEquip", Bool(HasCallback)),
        });
    }

    public sealed class SkillDefinitionDocument : AddonDefinitionDocument
    {
        public const string RootElementName = "CSkill";

        public override AddonDocumentKind Kind => AddonDocumentKind.Skill;

        public override string CallbackName => "OnEnable";

        public string ItemId { get; set; } = string.Empty;

        public string TitleKey { get; set; } = string.Empty;

        public string DescriptionKey { get; set; } = string.Empty;

        public string Icon { get; set; } = string.Empty;

        public AddonSkillUnlockPolicy Unlock { get; set; } = AddonSkillUnlockPolicy.ConsumeOwnerItem;

        /// <summary>技能菜单里的分页。</summary>
        public AddonSkillTab Tab { get; set; } = AddonSkillTab.Attack;

        /// <summary>触发键（见 <see cref="AddonSkillKeys"/>）；不为空时生成代码转调作者写的 OnTrigger。</summary>
        public string TriggerKey { get; set; } = string.Empty;

        /// <summary>按键触发的回调名，有触发键时必须有这个方法。</summary>
        public const string TriggerCallbackName = "OnTrigger";

        public bool HasTrigger => !string.IsNullOrWhiteSpace(TriggerKey);

        public static SkillDefinitionDocument CreateTemplate() => new SkillDefinitionDocument
        {
            Id = "local.skill",
            TitleKey = "New Skill",
        };

        public static SkillDefinitionDocument Parse(string xml)
        {
            XElement root = ParseRoot(xml, RootElementName);
            return new SkillDefinitionDocument
            {
                Version = IntAttribute(root, "Version", true, 1),
                Id = Attribute(root, "Id"),
                ItemId = Attribute(root, "ItemId"),
                TitleKey = Attribute(root, "TitleKey"),
                DescriptionKey = Attribute(root, "DescriptionKey"),
                Icon = Attribute(root, "Icon"),
                Unlock = EnumAttribute(root, "Unlock", AddonSkillUnlockPolicy.ConsumeOwnerItem),
                Tab = EnumAttribute(root, "Tab", AddonSkillTab.Attack),
                TriggerKey = Attribute(root, "TriggerKey"),
                HasCallback = BoolAttribute(root, "OnEnable"),
            };
        }

        public string ToXml() => SingleElementDocument(RootElementName, new[]
        {
            Attr("Version", Int(Version)),
            Attr("Id", Id),
            Attr("ItemId", ItemId),
            Attr("TitleKey", TitleKey),
            Attr("DescriptionKey", DescriptionKey),
            Attr("Icon", Icon),
            Attr("Unlock", Unlock.ToString()),
            Attr("Tab", Tab.ToString()),
            Attr("TriggerKey", TriggerKey),
            Attr("OnEnable", Bool(HasCallback)),
        });
    }
}
