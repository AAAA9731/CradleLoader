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

        /// <summary>回调方法名，也是文件里记开关的属性名：OnUse、OnExplode、OnEat、OnEquip、OnEnable。</summary>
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
            IEnumerable<KeyValuePair<string, string>> attributes) =>
            SingleElementDocument(rootElementName, attributes, Array.Empty<string>());

        /// <summary>
        /// 有子元素时根元素写成开始和结束标签，每个子元素（用 <see cref="Element"/> 生成）一行、缩进两格。
        /// </summary>
        protected static string SingleElementDocument(
            string rootElementName,
            IEnumerable<KeyValuePair<string, string>> attributes,
            IEnumerable<string> children)
        {
            var text = new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<");
            text.Append(rootElementName).Append(AttributeText(attributes));
            List<string> lines = new List<string>(children);
            if (lines.Count == 0)
            {
                return text.Append(" />\r\n").ToString();
            }

            text.Append(">\r\n");
            foreach (string line in lines)
            {
                text.Append("  ").Append(line).Append("\r\n");
            }

            return text.Append("</").Append(rootElementName).Append(">\r\n").ToString();
        }

        /// <summary>自结束的子元素，如 <c>&lt;Use HP="18" /&gt;</c>。</summary>
        protected static string Element(string name, IEnumerable<KeyValuePair<string, string>> attributes) =>
            "<" + name + AttributeText(attributes) + " />";

        private static string AttributeText(IEnumerable<KeyValuePair<string, string>> attributes)
        {
            var text = new StringBuilder();
            foreach (KeyValuePair<string, string> attribute in attributes)
            {
                text.Append(' ').Append(attribute.Key).Append("=\"").Append(Escape(attribute.Value)).Append('"');
            }

            return text.ToString();
        }

        protected static KeyValuePair<string, string> Attr(string name, string value) =>
            new KeyValuePair<string, string>(name, value);
    }

    /// <summary>
    /// 物品的使用效果（<c>Use</c> 子元素），见 <see cref="AddonItemEffects"/>。数值为 null 表示不用这个效果；全部为空时不写入文件。
    /// </summary>
    public sealed class ItemUseDocument
    {
        /// <summary>回复 HP；负数减少 HP。</summary>
        public int? Hp { get; set; }

        /// <summary>修复 MP 槽的裂痕。</summary>
        public int? MpCrack { get; set; }

        /// <summary>回复 MP；负数消耗 MP。</summary>
        public int? Mp { get; set; }

        /// <summary>提高 EP；负数降低 EP。运行时取反后交给原版的 CURE_EP。</summary>
        public int? Ep { get; set; }

        /// <summary>解除的状态名，用 <c>|</c> 连。</summary>
        public string Cure { get; set; } = string.Empty;

        /// <summary>施加的状态名，用 <c>|</c> 连。</summary>
        public string Apply { get; set; } = string.Empty;

        /// <summary>施加状态的强度，只在 <see cref="Apply"/> 非空时写入。</summary>
        public int ApplyLevel { get; set; } = 1;

        /// <summary>最高品质（grade 4）时的倍率；品质 0 时每个数值为 ×1。</summary>
        public float GradeMultiplier { get; set; } = AddonItemEffects.DefaultGradeMultiplier;

        public bool IsEmpty =>
            Hp == null && MpCrack == null && Mp == null && Ep == null && Cure.Length == 0 && Apply.Length == 0;
    }

    /// <summary>烹饪信息（<c>Cooking</c> 子元素）：食材类型和用它做的菜带的效果。<see cref="Type"/> 为空时不是食材，不写入文件。</summary>
    public sealed class ItemCookingDocument
    {
        /// <summary>食材类型，见 <see cref="AddonItemEffects.CookingTypes"/>；空串表示不是食材。</summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>用它做的菜带来的饱腹度。</summary>
        public int Fullness { get; set; } = 1;

        /// <summary>料理效果，<c>EFFECT:power</c> 用 <c>|</c> 连，如 <c>MAXHP:45|ATK_MAGIC:40</c>。</summary>
        public string Effects { get; set; } = string.Empty;

        public bool IsEmpty => Type.Length == 0;
    }

    /// <summary>
    /// 法杖信息（<c>Staff</c> 子元素）。
    /// 数值属性以 <see cref="AddonStaffStat.Name"/> 为键存在 <see cref="Stats"/> 里，写文件时跳过空值。
    /// </summary>
    public sealed class ItemStaffDocument
    {
        /// <summary>属性名到数值文字，如 <c>1 1.4</c>；没有的属性是 ×1。</summary>
        public Dictionary<string, string> Stats { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>光效颜色，见 <see cref="AddonColor"/>。</summary>
        public string Color { get; set; } = AddonStaffStats.DefaultColor;

        /// <summary>法杖头沿杖身的位置，像素，越大越靠近杖尖。</summary>
        public float HeadX { get; set; }

        /// <summary>法杖头垂直于杖身的位置，像素。</summary>
        public float HeadY { get; set; }

        /// <summary>光效形状，见 <see cref="AddonStaffStats.TryParseGlowPath"/>；空串是原版的圆形光效。</summary>
        public string GlowPath { get; set; } = string.Empty;

        /// <summary>法杖图片的 Res 图片 id；空串是默认法杖的外观。</summary>
        public string Look { get; set; } = string.Empty;

        /// <summary>
        /// 数值属性填上各自的默认值，其余字段保持属性的初值。
        /// </summary>
        public static ItemStaffDocument CreateDefault()
        {
            var staff = new ItemStaffDocument();
            foreach (AddonStaffStat stat in AddonStaffStats.All)
            {
                if (stat.Default.Length > 0)
                {
                    staff.Stats[stat.Name] = stat.Default;
                }
            }

            return staff;
        }
    }

    /// <summary>
    /// 手雷信息（<c>Grenade</c> 子元素）。
    /// 数值的写法见 <see cref="AddonGradeValues"/>。
    /// </summary>
    public sealed class ItemGrenadeDocument
    {
        /// <summary>手雷类型，见 <see cref="AddonGrenadeTypes"/>。</summary>
        public string Type { get; set; } = AddonGrenadeTypes.DefaultType;

        /// <summary>HP 伤害，品质 0 和品质 4 的值。</summary>
        public string Damage { get; set; } = "220 350";

        /// <summary>MP 伤害，写法同 <see cref="Damage"/>。</summary>
        public string MpDamage { get; set; } = "0";

        /// <summary>爆炸半径，单位是格，写法同 <see cref="Damage"/>。</summary>
        public string Radius { get; set; } = "2.9 3.3";

        /// <summary>瞄准弧线和爆炸圈的颜色，见 <see cref="AddonColor"/>；空串是游戏里该类型的颜色。</summary>
        public string Color { get; set; } = string.Empty;

        /// <summary>取 <paramref name="type"/> 的默认数值；不认识的类型按 <see cref="AddonGrenadeTypes.DefaultType"/> 处理。</summary>
        public static ItemGrenadeDocument CreateDefault(string type)
        {
            AddonGrenadeType grenade = AddonGrenadeTypes.Find(type) ?? AddonGrenadeTypes.Find(AddonGrenadeTypes.DefaultType);
            return new ItemGrenadeDocument
            {
                Type = grenade.Name,
                Damage = grenade.Damage,
                MpDamage = grenade.MpDamage,
                Radius = grenade.Radius,
            };
        }
    }

    /// <summary>
    /// 宝箱信息（<c>Chest</c> 子元素）。
    /// 奖品表的写法见 <see cref="AddonChestPrizes"/>。
    /// </summary>
    public sealed class ItemChestDocument
    {
        /// <summary>稀有宝箱：原版 rarelity 记为 100（is_rare）。</summary>
        public bool Rare { get; set; }

        /// <summary>宝箱的颜色，见 <see cref="AddonColor"/>。</summary>
        public string Color { get; set; } = AddonChestPrizes.DefaultColor;

        /// <summary>奖品表，见 <see cref="AddonChestPrizes"/>。</summary>
        public string Prizes { get; set; } = string.Empty;
    }

    /// <summary>
    /// 食物信息（<c>Food</c> 子元素）。
    /// 效果的写法见 <see cref="AddonFoodEffects"/>。
    /// </summary>
    public sealed class ItemFoodDocument
    {
        /// <summary>吃下后填进胃的量，1 到 <see cref="AddonFoodEffects.MaxFullness"/>。</summary>
        public int Fullness { get; set; } = 4;

        /// <summary>这道食物的效果，见 <see cref="AddonFoodEffects"/>。</summary>
        public string Effects { get; set; } = string.Empty;

        /// <summary>喝下去而不是吃下去；需要物品栏里有空瓶子。</summary>
        public bool Drink { get; set; }

        /// <summary>战斗中能吃；饮料总能喝。</summary>
        public bool EdibleInBattle { get; set; }

        /// <summary>会变质。</summary>
        public bool Rots { get; set; }

        /// <summary>消化速度的倍数，大于 0。</summary>
        public float DigestRate { get; set; } = 1f;
    }

    public sealed class ItemDefinitionDocument : AddonDefinitionDocument
    {
        public const string RootElementName = "CItem";

        public override AddonDocumentKind Kind => AddonDocumentKind.Item;

        public override string CallbackName => ItemKind == AddonItemKind.Grenade ? "OnExplode" : ItemKind == AddonItemKind.Food ? "OnEat" : "OnUse";

        /// <summary>物品的种类：普通物品、魔法杖（<c>Staff</c>）、手雷（<c>Grenade</c>）、宝箱（<c>Chest</c>）或食物（<c>Food</c>）。</summary>
        public AddonItemKind ItemKind { get; set; } = AddonItemKind.Item;

        /// <summary>法杖信息，只在 <see cref="ItemKind"/> 为 <c>Staff</c> 时写入。</summary>
        public ItemStaffDocument Staff { get; set; } = new ItemStaffDocument();

        /// <summary>手雷信息，只在 <see cref="ItemKind"/> 为 <c>Grenade</c> 时写入。</summary>
        public ItemGrenadeDocument Grenade { get; set; } = ItemGrenadeDocument.CreateDefault(AddonGrenadeTypes.DefaultType);

        /// <summary>宝箱信息，只在 <see cref="ItemKind"/> 为 <c>Chest</c> 时写入。</summary>
        public ItemChestDocument Chest { get; set; } = new ItemChestDocument();

        /// <summary>食物信息，只在 <see cref="ItemKind"/> 为 <c>Food</c> 时写入。</summary>
        public ItemFoodDocument Food { get; set; } = new ItemFoodDocument();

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

        /// <summary>使用效果，空时或魔法杖不写。</summary>
        public ItemUseDocument Use { get; set; } = new ItemUseDocument();

        /// <summary>烹饪信息，空时或魔法杖不写。</summary>
        public ItemCookingDocument Cooking { get; set; } = new ItemCookingDocument();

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
                HasCallback = CallbackAttribute(root),
                ItemKind = EnumAttribute(root, "Kind", AddonItemKind.Item),
                Use = ParseUse(root.Element("Use")),
                Cooking = ParseCooking(root.Element("Cooking")),
                Staff = ParseStaff(root.Element("Staff")),
                Grenade = ParseGrenade(root.Element("Grenade")),
                Chest = ParseChest(root.Element("Chest")),
                Food = ParseFood(root.Element("Food")),
            };
        }

        public string ToXml()
        {
            var children = new List<string>();
            if (ItemKind == AddonItemKind.Item && !Use.IsEmpty)
            {
                children.Add(Element("Use", UseAttributes(Use)));
            }

            if (ItemKind == AddonItemKind.Item && !Cooking.IsEmpty)
            {
                children.Add(Element("Cooking", new[]
                {
                    Attr("Type", Cooking.Type),
                    Attr("Fullness", Int(Cooking.Fullness)),
                    Attr("Effects", Cooking.Effects),
                }));
            }

            if (ItemKind == AddonItemKind.Staff)
            {
                children.Add(Element("Staff", StaffAttributes(Staff)));
            }

            if (ItemKind == AddonItemKind.Grenade)
            {
                children.Add(Element("Grenade", GrenadeAttributes(Grenade)));
            }

            if (ItemKind == AddonItemKind.Chest)
            {
                children.Add(Element("Chest", ChestAttributes(Chest)));
            }

            if (ItemKind == AddonItemKind.Food)
            {
                children.Add(Element("Food", FoodAttributes(Food)));
            }

            var attributes = new List<KeyValuePair<string, string>>
            {
                Attr("Version", Int(Version)),
                Attr("Id", Id),
            };
            if (ItemKind != AddonItemKind.Item)
            {
                attributes.Add(Attr("Kind", ItemKind.ToString()));
            }

            attributes.AddRange(new[]
            {
                Attr("NameKey", NameKey),
                Attr("DescriptionKey", DescriptionKey),
                Attr("Icon", Icon),
                Attr("Color", Color),
                Attr("Price", Int(Price)),
                Attr("StackLimit", Int(StackLimit)),
                Attr("Category", Category),
                Attr(CallbackName, Bool(HasCallback)),
            });

            return SingleElementDocument(RootElementName, attributes, children);
        }

        private static List<KeyValuePair<string, string>> UseAttributes(ItemUseDocument use)
        {
            var attributes = new List<KeyValuePair<string, string>>();
            AddNumber(attributes, "HP", use.Hp);
            AddNumber(attributes, "MPCrack", use.MpCrack);
            AddNumber(attributes, "MP", use.Mp);
            AddNumber(attributes, "EP", use.Ep);
            if (use.Cure.Length > 0)
            {
                attributes.Add(Attr("Cure", use.Cure));
            }

            if (use.Apply.Length > 0)
            {
                attributes.Add(Attr("Apply", use.Apply));
                attributes.Add(Attr("ApplyLevel", Int(use.ApplyLevel)));
            }

            attributes.Add(Attr("GradeMultiplier", use.GradeMultiplier.ToString("R", CultureInfo.InvariantCulture)));
            return attributes;
        }

        private static void AddNumber(List<KeyValuePair<string, string>> attributes, string name, int? value)
        {
            if (value.HasValue)
            {
                attributes.Add(Attr(name, Int(value.Value)));
            }
        }

        private static ItemUseDocument ParseUse(XElement element)
        {
            if (element == null)
            {
                return new ItemUseDocument();
            }

            return new ItemUseDocument
            {
                Hp = OptionalIntAttribute(element, "HP"),
                MpCrack = OptionalIntAttribute(element, "MPCrack"),
                Mp = OptionalIntAttribute(element, "MP"),
                Ep = OptionalIntAttribute(element, "EP"),
                Cure = Attribute(element, "Cure"),
                Apply = Attribute(element, "Apply"),
                ApplyLevel = IntAttribute(element, "ApplyLevel", false, 1),
                GradeMultiplier = GradeMultiplierAttribute(element),
            };
        }

        private static int? OptionalIntAttribute(XElement element, string name) =>
            element.Attribute(name) == null ? (int?)null : IntAttribute(element, name, false, 0);

        private static float GradeMultiplierAttribute(XElement element)
        {
            XAttribute attribute = element.Attribute("GradeMultiplier");
            if (attribute == null)
            {
                return AddonItemEffects.DefaultGradeMultiplier;
            }

            if (!float.TryParse(attribute.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            {
                throw new AddonFormatException(
                    "Attribute 'GradeMultiplier' on <" + element.Name.LocalName + "> must be a number.");
            }

            return value;
        }

        private static ItemCookingDocument ParseCooking(XElement element)
        {
            if (element == null)
            {
                return new ItemCookingDocument();
            }

            return new ItemCookingDocument
            {
                Type = Attribute(element, "Type"),
                Fullness = IntAttribute(element, "Fullness", false, 1),
                Effects = Attribute(element, "Effects"),
            };
        }

        /// <summary>回调开关：按 OnExplode、OnEat、OnUse 的顺序，取文件里第一个出现的属性。</summary>
        private static bool CallbackAttribute(XElement root)
        {
            if (root.Attribute("OnExplode") != null)
            {
                return BoolAttribute(root, "OnExplode");
            }

            if (root.Attribute("OnEat") != null)
            {
                return BoolAttribute(root, "OnEat");
            }

            return BoolAttribute(root, "OnUse");
        }

        private static readonly string[] StaffFields = { "Color", "HeadX", "HeadY", "GlowPath", "Look" };

        private static ItemStaffDocument ParseStaff(XElement element)
        {
            if (element == null)
            {
                return ItemStaffDocument.CreateDefault();
            }

            var staff = new ItemStaffDocument
            {
                Color = Attribute(element, "Color", AddonStaffStats.DefaultColor),
                HeadX = StaffNumber(element, "HeadX"),
                HeadY = StaffNumber(element, "HeadY"),
                GlowPath = Attribute(element, "GlowPath"),
                Look = Attribute(element, "Look"),
            };
            foreach (XAttribute attribute in element.Attributes())
            {
                string name = attribute.Name.LocalName;
                if (Array.IndexOf(StaffFields, name) >= 0)
                {
                    continue;
                }

                if (AddonStaffStats.Find(name) == null)
                {
                    throw new AddonFormatException("Unknown attribute '" + name + "' on <Staff>.");
                }

                if (!AddonStaffStats.TryParseValue(attribute.Value, out _))
                {
                    throw new AddonFormatException("Attribute '" + name + "' on <Staff> must be one or two numbers.");
                }

                staff.Stats[name] = attribute.Value;
            }

            return staff;
        }

        private static float StaffNumber(XElement element, string name)
        {
            XAttribute attribute = element.Attribute(name);
            if (attribute == null)
            {
                return 0f;
            }

            if (!float.TryParse(attribute.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            {
                throw new AddonFormatException("Attribute '" + name + "' on <Staff> must be a number.");
            }

            return value;
        }

        private static List<KeyValuePair<string, string>> StaffAttributes(ItemStaffDocument staff)
        {
            var attributes = new List<KeyValuePair<string, string>>
            {
                Attr("Color", staff.Color),
                Attr("HeadX", staff.HeadX.ToString("R", CultureInfo.InvariantCulture)),
                Attr("HeadY", staff.HeadY.ToString("R", CultureInfo.InvariantCulture)),
                Attr("GlowPath", staff.GlowPath),
                Attr("Look", staff.Look),
            };
            foreach (AddonStaffStat stat in AddonStaffStats.All)
            {
                if (staff.Stats.TryGetValue(stat.Name, out string value) && !string.IsNullOrWhiteSpace(value))
                {
                    attributes.Add(Attr(stat.Name, value));
                }
            }

            return attributes;
        }

        private static readonly string[] GrenadeFields = { "Type", "Damage", "MpDamage", "Radius", "Color" };

        private static ItemGrenadeDocument ParseGrenade(XElement element)
        {
            if (element == null)
            {
                return ItemGrenadeDocument.CreateDefault(AddonGrenadeTypes.DefaultType);
            }

            foreach (XAttribute attribute in element.Attributes())
            {
                string name = attribute.Name.LocalName;
                if (Array.IndexOf(GrenadeFields, name) < 0)
                {
                    throw new AddonFormatException("Unknown attribute '" + name + "' on <Grenade>.");
                }
            }

            string typeName = Attribute(element, "Type", AddonGrenadeTypes.DefaultType);
            AddonGrenadeType grenade = AddonGrenadeTypes.Find(typeName);
            if (grenade == null)
            {
                throw new AddonFormatException("Attribute 'Type' on <Grenade> has an unknown value '" + typeName + "'.");
            }

            return new ItemGrenadeDocument
            {
                Type = grenade.Name,
                Damage = GrenadeNumbers(element, "Damage", grenade.Damage),
                MpDamage = GrenadeNumbers(element, "MpDamage", grenade.MpDamage),
                Radius = GrenadeNumbers(element, "Radius", grenade.Radius),
                Color = Attribute(element, "Color"),
            };
        }

        /// <summary>数值属性缺省时用该类型的默认值；写了但不是一个或两个非负数时抛出。</summary>
        private static string GrenadeNumbers(XElement element, string name, string fallback)
        {
            string text = Attribute(element, name, fallback);
            if (!AddonGradeValues.TryParse(text, out float[] values) || values.Length == 0)
            {
                throw new AddonFormatException("Attribute '" + name + "' on <Grenade> must be one or two numbers.");
            }

            return text;
        }

        private static List<KeyValuePair<string, string>> GrenadeAttributes(ItemGrenadeDocument grenade)
        {
            return new List<KeyValuePair<string, string>>
            {
                Attr("Type", grenade.Type),
                Attr("Damage", grenade.Damage),
                Attr("MpDamage", grenade.MpDamage),
                Attr("Radius", grenade.Radius),
                Attr("Color", grenade.Color),
            };
        }

        private static readonly string[] ChestFields = { "Rare", "Color", "Prizes" };

        private static readonly string[] FoodFields = { "Fullness", "Effects", "Drink", "EdibleInBattle", "Rots", "DigestRate" };

        private static void RejectUnknownAttributes(XElement element, string[] fields)
        {
            foreach (XAttribute attribute in element.Attributes())
            {
                if (Array.IndexOf(fields, attribute.Name.LocalName) < 0)
                {
                    throw new AddonFormatException(
                        "Unknown attribute '" + attribute.Name.LocalName + "' on <" + element.Name.LocalName + ">.");
                }
            }
        }

        private static ItemChestDocument ParseChest(XElement element)
        {
            if (element == null)
            {
                return new ItemChestDocument();
            }

            RejectUnknownAttributes(element, ChestFields);
            string prizes = Attribute(element, "Prizes");
            if (!AddonChestPrizes.TryParse(prizes, out _, out string prizeError))
            {
                throw new AddonFormatException("Attribute 'Prizes' on <Chest> is invalid. " + prizeError);
            }

            string color = Attribute(element, "Color", AddonChestPrizes.DefaultColor);
            if (!AddonColor.TryParse(color, out _))
            {
                throw new AddonFormatException("Attribute 'Color' on <Chest> must be #RRGGBB or #AARRGGBB.");
            }

            return new ItemChestDocument
            {
                Rare = BoolAttribute(element, "Rare"),
                Color = color,
                Prizes = prizes,
            };
        }

        private static List<KeyValuePair<string, string>> ChestAttributes(ItemChestDocument chest)
        {
            return new List<KeyValuePair<string, string>>
            {
                Attr("Rare", Bool(chest.Rare)),
                Attr("Color", chest.Color),
                Attr("Prizes", chest.Prizes),
            };
        }

        private static ItemFoodDocument ParseFood(XElement element)
        {
            if (element == null)
            {
                return new ItemFoodDocument();
            }

            RejectUnknownAttributes(element, FoodFields);
            int fullness = IntAttribute(element, "Fullness", false, new ItemFoodDocument().Fullness);
            if (fullness < 1 || fullness > AddonFoodEffects.MaxFullness)
            {
                throw new AddonFormatException(
                    "Attribute 'Fullness' on <Food> must be an integer from 1 to " + AddonFoodEffects.MaxFullness + ".");
            }

            string effects = Attribute(element, "Effects");
            if (!AddonFoodEffects.TryParse(effects, out _, out string effectError))
            {
                throw new AddonFormatException("Attribute 'Effects' on <Food> is invalid. " + effectError);
            }

            return new ItemFoodDocument
            {
                Fullness = fullness,
                Effects = effects,
                Drink = BoolAttribute(element, "Drink"),
                EdibleInBattle = BoolAttribute(element, "EdibleInBattle"),
                Rots = BoolAttribute(element, "Rots"),
                DigestRate = DigestRateAttribute(element),
            };
        }

        private static float DigestRateAttribute(XElement element)
        {
            XAttribute attribute = element.Attribute("DigestRate");
            if (attribute == null)
            {
                return new ItemFoodDocument().DigestRate;
            }

            if (!float.TryParse(attribute.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ||
                float.IsNaN(value) || float.IsInfinity(value) || value <= 0)
            {
                throw new AddonFormatException("Attribute 'DigestRate' on <Food> must be a number above 0.");
            }

            return value;
        }

        private static List<KeyValuePair<string, string>> FoodAttributes(ItemFoodDocument food)
        {
            return new List<KeyValuePair<string, string>>
            {
                Attr("Fullness", Int(food.Fullness)),
                Attr("Effects", food.Effects),
                Attr("Drink", Bool(food.Drink)),
                Attr("EdibleInBattle", Bool(food.EdibleInBattle)),
                Attr("Rots", Bool(food.Rots)),
                Attr("DigestRate", food.DigestRate.ToString("R", CultureInfo.InvariantCulture)),
            };
        }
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
