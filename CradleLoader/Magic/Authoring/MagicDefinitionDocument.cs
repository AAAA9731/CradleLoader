using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace CradleLoader.Magic.Authoring
{
    /// <summary>
    /// Thrown when a <c>.cmagic</c> cannot be read: broken XML, a root that is not <c>Magic</c>, unknown elements or attributes,
    /// invalid values, or a format version out of range.
    /// </summary>
    public sealed class MagicFormatException : Exception
    {
        public MagicFormatException(string message) : base(message) { }

        public MagicFormatException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>One custom static property. Row order is the order of the generated properties.</summary>
    public sealed class MagicCustomProperty
    {
        public string Name { get; set; } = string.Empty;

        public MagicPropertyType Type { get; set; } = MagicPropertyType.Int;

        public string Value { get; set; } = "0";

        public MagicCustomProperty Clone() => new MagicCustomProperty
        {
            Name = Name,
            Type = Type,
            Value = Value,
        };
    }

    /// <summary>
    /// In-memory model of <c>.cmagic</c>, plus reading and writing its canonical XML. Depends only on the BCL (CradleToolkit links this file);
    /// does not reference Unity, BepInEx, Harmony, the game assemblies, Visual Studio or WPF. Missing attributes take default values;
    /// throws <see cref="MagicFormatException"/> when the file cannot be read.
    /// </summary>
    public sealed class MagicDefinitionDocument
    {
        public const string RootElementName = "Magic";
        public const string BaseElementName = "Base";
        public const string PropertiesElementName = "Properties";
        public const string PropertyElementName = "Property";

        /// <summary>Values of optional attributes when not written, matching the field defaults of vanilla <c>MKind</c>.</summary>
        public const float DefaultPrepareTime = 14f;
        public const float DefaultManaDrainLock = 5f;
        public const int DefaultProjectilePower = 100;
        public const float DefaultShotgunRatio = 1.5f;
        public const float DefaultSuperArmorTiredTime = 0f;

        /// <summary>Placeholder Id written by the template; authors should change it to the mod's own stable Id in the definition editor.</summary>
        public const string TemplateId = "local.magic";

        public int Version { get; set; } = MagicFormatVersion.Current;

        public string Id { get; set; } = string.Empty;

        // -- Display properties: Name and Description are plain text or &&key localization keys; Icon is a Res image id (e.g. Icons.Fireball), empty for the default icon.

        public string Name { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public string Icon { get; set; } = string.Empty;

        // -- Required base properties: 0 when not written; authors should fill them in.

        public int MpCost { get; set; }

        public float CastTime { get; set; }

        public float MpCrystalizeRatio { get; set; }

        public float NeutralCrystalizeRatio { get; set; }

        // -- Optional base properties: default to the field defaults of vanilla MKind when missing, but the canonical form always writes them.

        public float PrepareTime { get; set; } = DefaultPrepareTime;

        public float ManaDrainLock { get; set; } = DefaultManaDrainLock;

        public int ProjectilePower { get; set; } = DefaultProjectilePower;

        public float ShotgunRatio { get; set; } = DefaultShotgunRatio;

        public float SuperArmorTiredTime { get; set; } = DefaultSuperArmorTiredTime;

        public List<MagicCustomProperty> Properties { get; } = new List<MagicCustomProperty>();

        /// <summary>Template/new document: base values from the vanilla White Arrow, Name, Description and Icon empty.</summary>
        public static MagicDefinitionDocument CreateTemplate() => new MagicDefinitionDocument
        {
            Version = MagicFormatVersion.Current,
            Id = TemplateId,
            MpCost = 20,
            CastTime = 25f,
            MpCrystalizeRatio = 0.45f,
            NeutralCrystalizeRatio = 0.25f,
            PrepareTime = 7f,
            ManaDrainLock = 45f,
            ProjectilePower = 100,
            ShotgunRatio = 2f,
            SuperArmorTiredTime = 10f,
        };

        // ==================== Read ====================

        /// <summary>Parses a <c>.cmagic</c>. Throws <see cref="MagicFormatException"/> when it cannot be read.</summary>
        public static MagicDefinitionDocument Parse(string xml)
        {
            XDocument xdoc;
            try
            {
                var settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    CloseInput = true,
                };

                using (var reader = XmlReader.Create(new StringReader(xml ?? string.Empty), settings))
                {
                    xdoc = XDocument.Load(reader);
                }
            }
            catch (Exception ex)
            {
                throw new MagicFormatException("This is not well-formed XML: " + ex.Message, ex);
            }

            XElement root = xdoc.Root;
            if (root == null || root.Name.LocalName != RootElementName || root.Name.NamespaceName.Length != 0)
            {
                throw new MagicFormatException("The root element must be <" + RootElementName + ">.");
            }

            var document = new MagicDefinitionDocument();
            document.ReadRoot(root);
            document.ReadBase(root);
            document.ReadProperties(root);
            document.RejectUnknownElements(root);
            return document;
        }

        private void ReadRoot(XElement root)
        {
            foreach (XAttribute attribute in root.Attributes())
            {
                switch (attribute.Name.LocalName)
                {
                    case "Version":
                        Version = ReadInt(attribute);
                        break;
                    case "Id":
                        Id = attribute.Value;
                        break;
                    case "Name":
                        Name = attribute.Value;
                        break;
                    case "Description":
                        Description = attribute.Value;
                        break;
                    case "Icon":
                        Icon = attribute.Value;
                        break;
                    default:
                        throw Unknown(attribute.Name.LocalName, RootElementName);
                }
            }

            if (Version > MagicFormatVersion.Current)
            {
                throw new MagicFormatException(
                    "Format version " + Version + " is newer than this tooling supports (" +
                    MagicFormatVersion.Current + ").");
            }

            if (Version < MagicFormatVersion.Minimum)
            {
                throw new MagicFormatException(
                    "Format version " + Version + " is older than the minimum supported version (" +
                    MagicFormatVersion.Minimum + ").");
            }
        }

        private void ReadBase(XElement root)
        {
            XElement element = root.Element(BaseElementName);
            if (element == null)
            {
                return;
            }

            foreach (XAttribute attribute in element.Attributes())
            {
                switch (attribute.Name.LocalName)
                {
                    case "MpCost": MpCost = ReadInt(attribute); break;
                    case "ProjectilePower": ProjectilePower = ReadInt(attribute); break;
                    case "CastTime": CastTime = ReadFloat(attribute); break;
                    case "MpCrystalizeRatio": MpCrystalizeRatio = ReadFloat(attribute); break;
                    case "NeutralCrystalizeRatio": NeutralCrystalizeRatio = ReadFloat(attribute); break;
                    case "PrepareTime": PrepareTime = ReadFloat(attribute); break;
                    case "ManaDrainLock": ManaDrainLock = ReadFloat(attribute); break;
                    case "ShotgunRatio": ShotgunRatio = ReadFloat(attribute); break;
                    case "SuperArmorTiredTime": SuperArmorTiredTime = ReadFloat(attribute); break;
                    default: throw Unknown(attribute.Name.LocalName, BaseElementName);
                }
            }
        }

        private void ReadProperties(XElement root)
        {
            XElement container = root.Element(PropertiesElementName);
            if (container == null)
            {
                return;
            }

            foreach (XAttribute attribute in container.Attributes())
            {
                throw Unknown(attribute.Name.LocalName, PropertiesElementName);
            }

            foreach (XElement element in container.Elements())
            {
                if (element.Name.LocalName != PropertyElementName)
                {
                    throw new MagicFormatException(
                        "Unknown element <" + element.Name.LocalName + "> inside <" + PropertiesElementName + ">.");
                }

                var property = new MagicCustomProperty();
                foreach (XAttribute attribute in element.Attributes())
                {
                    switch (attribute.Name.LocalName)
                    {
                        case "Name":
                            property.Name = attribute.Value;
                            break;
                        case "Value":
                            property.Value = attribute.Value;
                            break;
                        case "Type":
                            if (!MagicPropertyValue.TryParseType(attribute.Value, out MagicPropertyType type))
                            {
                                throw new MagicFormatException(
                                    "Unknown property type '" + attribute.Value +
                                    "'; expected Int, Float, Bool or String.");
                            }

                            property.Type = type;
                            break;
                        default:
                            throw Unknown(attribute.Name.LocalName, PropertyElementName);
                    }
                }

                Properties.Add(property);
            }
        }

        private void RejectUnknownElements(XElement root)
        {
            foreach (XElement element in root.Elements())
            {
                string name = element.Name.LocalName;
                if (name != BaseElementName && name != PropertiesElementName)
                {
                    throw new MagicFormatException(
                        "Unknown element <" + name + "> inside <" + RootElementName + ">.");
                }
            }
        }

        private static int ReadInt(XAttribute attribute)
        {
            if (MagicPropertyValue.TryParseInt(attribute.Value, out int value))
            {
                return value;
            }

            throw new MagicFormatException(
                attribute.Name.LocalName + " must be a decimal integer, but it is '" + attribute.Value + "'.");
        }

        private static float ReadFloat(XAttribute attribute)
        {
            if (MagicPropertyValue.TryParseFloat(attribute.Value, out float value))
            {
                return value;
            }

            throw new MagicFormatException(
                attribute.Name.LocalName + " must be a number, but it is '" + attribute.Value + "'.");
        }

        private static MagicFormatException Unknown(string attributeName, string elementName) =>
            new MagicFormatException("Unknown attribute '" + attributeName + "' on <" + elementName + ">.");

        // ==================== Write ====================

        /// <summary>
        /// Canonical XML: fixed order of root attributes, <c>Base</c> and <c>Properties</c>, two-space indent, CRLF line endings.
        /// Version and all base values are always written, so later default changes do not affect existing files.
        /// </summary>
        public string ToXml()
        {
            var text = new StringBuilder();
            text.Append("<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n");
            text.Append("<").Append(RootElementName)
                .Append(" Version=\"").Append(MagicPropertyValue.FormatInt(Version)).Append("\"")
                .Append(" Id=\"").Append(Escape(Id)).Append("\"")
                .Append(" Name=\"").Append(Escape(Name)).Append("\"")
                .Append(" Description=\"").Append(Escape(Description)).Append("\"")
                .Append(" Icon=\"").Append(Escape(Icon)).Append("\">\r\n");

            text.Append("  <").Append(BaseElementName)
                .Append(" MpCost=\"").Append(MagicPropertyValue.FormatInt(MpCost)).Append("\"")
                .Append(" CastTime=\"").Append(MagicPropertyValue.FormatFloat(CastTime)).Append("\"")
                .Append(" MpCrystalizeRatio=\"").Append(MagicPropertyValue.FormatFloat(MpCrystalizeRatio)).Append("\"")
                .Append(" NeutralCrystalizeRatio=\"").Append(MagicPropertyValue.FormatFloat(NeutralCrystalizeRatio)).Append("\"")
                .Append(" PrepareTime=\"").Append(MagicPropertyValue.FormatFloat(PrepareTime)).Append("\"")
                .Append(" ManaDrainLock=\"").Append(MagicPropertyValue.FormatFloat(ManaDrainLock)).Append("\"")
                .Append(" ProjectilePower=\"").Append(MagicPropertyValue.FormatInt(ProjectilePower)).Append("\"")
                .Append(" ShotgunRatio=\"").Append(MagicPropertyValue.FormatFloat(ShotgunRatio)).Append("\"")
                .Append(" SuperArmorTiredTime=\"").Append(MagicPropertyValue.FormatFloat(SuperArmorTiredTime)).Append("\"")
                .Append(" />\r\n");

            if (Properties.Count == 0)
            {
                text.Append("  <").Append(PropertiesElementName).Append(" />\r\n");
            }
            else
            {
                text.Append("  <").Append(PropertiesElementName).Append(">\r\n");
                foreach (MagicCustomProperty property in Properties)
                {
                    text.Append("    <").Append(PropertyElementName)
                        .Append(" Name=\"").Append(Escape(property.Name)).Append("\"")
                        .Append(" Type=\"").Append(MagicPropertyValue.TypeToText(property.Type)).Append("\"")
                        .Append(" Value=\"").Append(Escape(property.Value)).Append("\"")
                        .Append(" />\r\n");
                }

                text.Append("  </").Append(PropertiesElementName).Append(">\r\n");
            }

            text.Append("</").Append(RootElementName).Append(">\r\n");
            return text.ToString();
        }

        /// <summary>Escapes an XML attribute value. Only escapes characters that would break attribute syntax or not read back equal.</summary>
        private static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            var text = new StringBuilder(value.Length);
            foreach (char c in value)
            {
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
    }
}
