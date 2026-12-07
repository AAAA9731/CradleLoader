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
        /// When on, generated code makes the same-named partial class implement the matching Behavior interface and registers it, forwarding to the <see cref="CallbackName"/> method
        /// the author writes in a file such as <c>X.citem.cs</c>.
        /// </summary>
        public bool HasCallback { get; set; }

        /// <summary>Callback method name, which is also the attribute name storing the switch in the file: OnUse, OnExplode, OnEat, OnEquip, OnEnable.</summary>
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

                // Characters XML 1.0 does not allow (\v, \f, \x01, lone surrogates…) could not be read back next time, so they are dropped.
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
        /// Single-element document: writes attributes in the given order. The three definition documents differ only in root element name and attribute table,
        /// so the joining rules are implemented once here.
        /// </summary>
        protected static string SingleElementDocument(
            string rootElementName,
            IEnumerable<KeyValuePair<string, string>> attributes) =>
            SingleElementDocument(rootElementName, attributes, Array.Empty<string>());

        /// <summary>
        /// With child elements the root is written as start and end tags, each child element (built with <see cref="Element"/>) on its own line, indented two spaces.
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

        /// <summary>Self-closing child element, such as <c>&lt;Use HP="18" /&gt;</c>.</summary>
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
    /// Use effects of an item (the <c>Use</c> child element); see <see cref="AddonItemEffects"/>. A null value means the effect is unused; when all are empty nothing is written to the file.
    /// </summary>
    public sealed class ItemUseDocument
    {
        /// <summary>Restores HP; negative reduces HP.</summary>
        public int? Hp { get; set; }

        /// <summary>Repairs cracks in the MP gauge.</summary>
        public int? MpCrack { get; set; }

        /// <summary>Restores MP; negative consumes MP.</summary>
        public int? Mp { get; set; }

        /// <summary>Raises EP; negative lowers EP. Negated at runtime and handed to the game's CURE_EP.</summary>
        public int? Ep { get; set; }

        /// <summary>Names of the states cured, joined with <c>|</c>.</summary>
        public string Cure { get; set; } = string.Empty;

        /// <summary>Names of the states applied, joined with <c>|</c>.</summary>
        public string Apply { get; set; } = string.Empty;

        /// <summary>Strength of the applied states, written only when <see cref="Apply"/> is not empty.</summary>
        public int ApplyLevel { get; set; } = 1;

        /// <summary>Multiplier at the highest grade (grade 4); at grade 0 every value is ×1.</summary>
        public float GradeMultiplier { get; set; } = AddonItemEffects.DefaultGradeMultiplier;

        public bool IsEmpty =>
            Hp == null && MpCrack == null && Mp == null && Ep == null && Cure.Length == 0 && Apply.Length == 0;
    }

    /// <summary>Cooking info (the <c>Cooking</c> child element): the ingredient type and the effects of dishes made with it. Not an ingredient and not written when <see cref="Type"/> is empty.</summary>
    public sealed class ItemCookingDocument
    {
        /// <summary>Ingredient type; see <see cref="AddonItemEffects.CookingTypes"/>. An empty string means not an ingredient.</summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>Fullness that dishes made with it give.</summary>
        public int Fullness { get; set; } = 1;

        /// <summary>Dish effects: <c>EFFECT:power</c> joined with <c>|</c>, such as <c>MAXHP:45|ATK_MAGIC:40</c>.</summary>
        public string Effects { get; set; } = string.Empty;

        public bool IsEmpty => Type.Length == 0;
    }

    /// <summary>
    /// Staff info (the <c>Staff</c> child element).
    /// Numeric attributes are stored in <see cref="Stats"/> keyed by <see cref="AddonStaffStat.Name"/>; empty values are skipped when writing the file.
    /// </summary>
    public sealed class ItemStaffDocument
    {
        /// <summary>Attribute name to value text, such as <c>1 1.4</c>; missing attributes are ×1.</summary>
        public Dictionary<string, string> Stats { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Glow color; see <see cref="AddonColor"/>.</summary>
        public string Color { get; set; } = AddonStaffStats.DefaultColor;

        /// <summary>Position of the staff head along the shaft, in pixels; larger is closer to the tip.</summary>
        public float HeadX { get; set; }

        /// <summary>Position of the staff head perpendicular to the shaft, in pixels.</summary>
        public float HeadY { get; set; }

        /// <summary>Glow shape; see <see cref="AddonStaffStats.TryParseGlowPath"/>. An empty string is the vanilla round glow.</summary>
        public string GlowPath { get; set; } = string.Empty;

        /// <summary>Res image id of the staff image; an empty string is the default staff's look.</summary>
        public string Look { get; set; } = string.Empty;

        /// <summary>
        /// Numeric attributes get their own defaults; other fields keep the attributes' initial values.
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
    /// Grenade info (the <c>Grenade</c> child element).
    /// See <see cref="AddonGradeValues"/> for how values are written.
    /// </summary>
    public sealed class ItemGrenadeDocument
    {
        /// <summary>Grenade type; see <see cref="AddonGrenadeTypes"/>.</summary>
        public string Type { get; set; } = AddonGrenadeTypes.DefaultType;

        /// <summary>HP damage: the values at grade 0 and grade 4.</summary>
        public string Damage { get; set; } = "220 350";

        /// <summary>MP damage, written like <see cref="Damage"/>.</summary>
        public string MpDamage { get; set; } = "0";

        /// <summary>Explosion radius in tiles, written like <see cref="Damage"/>.</summary>
        public string Radius { get; set; } = "2.9 3.3";

        /// <summary>Color of the aiming arc and blast circle; see <see cref="AddonColor"/>. An empty string is the game's color for that type.</summary>
        public string Color { get; set; } = string.Empty;

        /// <summary>Gets the default values of <paramref name="type"/>; unknown types are treated as <see cref="AddonGrenadeTypes.DefaultType"/>.</summary>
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
    /// Chest info (the <c>Chest</c> child element).
    /// See <see cref="AddonChestPrizes"/> for how the prize table is written.
    /// </summary>
    public sealed class ItemChestDocument
    {
        /// <summary>Rare chest: the game's rarelity is set to 100 (is_rare).</summary>
        public bool Rare { get; set; }

        /// <summary>Chest color; see <see cref="AddonColor"/>.</summary>
        public string Color { get; set; } = AddonChestPrizes.DefaultColor;

        /// <summary>Prize table; see <see cref="AddonChestPrizes"/>.</summary>
        public string Prizes { get; set; } = string.Empty;
    }

    /// <summary>
    /// Food info (the <c>Food</c> child element).
    /// See <see cref="AddonFoodEffects"/> for how effects are written.
    /// </summary>
    public sealed class ItemFoodDocument
    {
        /// <summary>How much it fills the stomach when eaten, 1 to <see cref="AddonFoodEffects.MaxFullness"/>.</summary>
        public int Fullness { get; set; } = 4;

        /// <summary>Effects of this food; see <see cref="AddonFoodEffects"/>.</summary>
        public string Effects { get; set; } = string.Empty;

        /// <summary>Drunk instead of eaten; needs an empty bottle in the inventory.</summary>
        public bool Drink { get; set; }

        /// <summary>Can be eaten in combat; drinks can always be drunk.</summary>
        public bool EdibleInBattle { get; set; }

        /// <summary>Spoils.</summary>
        public bool Rots { get; set; }

        /// <summary>Digestion speed multiplier, greater than 0.</summary>
        public float DigestRate { get; set; } = 1f;
    }

    public sealed class ItemDefinitionDocument : AddonDefinitionDocument
    {
        public const string RootElementName = "CItem";

        public override AddonDocumentKind Kind => AddonDocumentKind.Item;

        public override string CallbackName => ItemKind == AddonItemKind.Grenade ? "OnExplode" : ItemKind == AddonItemKind.Food ? "OnEat" : "OnUse";

        /// <summary>Kind of item: plain item, staff (<c>Staff</c>), grenade (<c>Grenade</c>), chest (<c>Chest</c>) or food (<c>Food</c>).</summary>
        public AddonItemKind ItemKind { get; set; } = AddonItemKind.Item;

        /// <summary>Staff info, written only when <see cref="ItemKind"/> is <c>Staff</c>.</summary>
        public ItemStaffDocument Staff { get; set; } = new ItemStaffDocument();

        /// <summary>Grenade info, written only when <see cref="ItemKind"/> is <c>Grenade</c>.</summary>
        public ItemGrenadeDocument Grenade { get; set; } = ItemGrenadeDocument.CreateDefault(AddonGrenadeTypes.DefaultType);

        /// <summary>Chest info, written only when <see cref="ItemKind"/> is <c>Chest</c>.</summary>
        public ItemChestDocument Chest { get; set; } = new ItemChestDocument();

        /// <summary>Food info, written only when <see cref="ItemKind"/> is <c>Food</c>.</summary>
        public ItemFoodDocument Food { get; set; } = new ItemFoodDocument();

        /// <summary>Display name: plain text, or <c>&amp;&amp;key</c> to look up the string table.</summary>
        public string NameKey { get; set; } = string.Empty;

        public string DescriptionKey { get; set; } = string.Empty;

        /// <summary>Vanilla item icon index (an index into <c>MTR.AItemIcon</c>); an empty string lets the game choose by category.</summary>
        public string Icon { get; set; } = string.Empty;

        /// <summary>See <see cref="AddonColor"/>.</summary>
        public string Color { get; set; } = string.Empty;

        public int Price { get; set; }

        public int StackLimit { get; set; } = 1;

        public string Category { get; set; } = "Other";

        /// <summary>Use effects; not written when empty or for staves.</summary>
        public ItemUseDocument Use { get; set; } = new ItemUseDocument();

        /// <summary>Cooking info; not written when empty or for staves.</summary>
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

        /// <summary>Callback switch: takes the first attribute present in the file, in the order OnExplode, OnEat, OnUse.</summary>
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

        /// <summary>Missing numeric attributes use the type's defaults; throws when one is written but is not one or two non-negative numbers.</summary>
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

        /// <summary>Tab in the skill menu.</summary>
        public AddonSkillTab Tab { get; set; } = AddonSkillTab.Attack;

        /// <summary>Trigger keys (see <see cref="AddonSkillKeys"/>); when not empty, generated code forwards to the author's OnTrigger.</summary>
        public string TriggerKey { get; set; } = string.Empty;

        /// <summary>Name of the key-triggered callback; the method is required when there are trigger keys.</summary>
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
