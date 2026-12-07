using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using CradleLoader.Map.Internal;

namespace CradleLoader.Map.Authoring
{
    /// <summary>CradleLoader's XML map source file; a readable, high-level wrapper of TMAP v4. Numeric rules (regexes, byte limits) come from the same source as
    /// <see cref="MapDraftValidator"/>; see <see cref="MapFormat"/>.</summary>
    public sealed class CmapDocument
    {
        /// <summary>The .cmap format version currently supported, which is 1.</summary>
        public const int CurrentVersion = 1;

        /// <summary>.cmap format version, mapped to the <c>version</c> attribute; <see cref="CurrentVersion"/> when omitted, and it must equal that.</summary>
        public int Version { get; set; } = CurrentVersion;
        /// <summary>Map key, mapped to the <c>key</c> attribute.</summary>
        public string Key { get; set; } = "new_map";
        /// <summary>Map width.</summary>
        public int Width { get; set; } = 32;
        /// <summary>Map height.</summary>
        public int Height { get; set; } = 18;
        /// <summary>Background color of the map.</summary>
        public string Background { get; set; } = "#F5FFEE";
        /// <summary>Map comment, mapped to the <c>comment</c> attribute; the game uses it as this map's Meta.</summary>
        public string Comment { get; set; } = "";

        /// <summary>Map script: source in the vanilla .cmd event script language. Written to m2d/&lt;key&gt;.cmd on install and read when the game enters the map; an empty string means no script, and install deletes the copy it wrote earlier.</summary>
        public string Script { get; set; } = "";
        /// <summary>Expected number of CSPs in the TMAP header.</summary>
        public int CspExpectedCount { get; set; }
        /// <summary>CSP keys in the TMAP header, mapped to the <c>value</c> attribute of <c>key</c> elements under <c>csp</c>.</summary>
        public List<string> CspKeys { get; } = new List<string>();
        /// <summary>Editor extra strings in the TMAP header, mapped to the <c>text</c> attribute of <c>value</c> under <c>editorAdditional</c>.</summary>
        public List<string> EditorAdditional { get; } = new List<string>();
        /// <summary>Mesh rectangles in the TMAP header, mapped to the <c>meshRects</c> element; at most 255.</summary>
        public List<CmapMeshRect> MeshRects { get; } = new List<CmapMeshRect>();
        /// <summary>Layers, from bottom to top.</summary>
        public List<CmapLayer> Layers { get; } = new List<CmapLayer>();

        /// <summary>Creates an empty document with a single main layer named <c>main</c>.</summary>
        public static CmapDocument CreateDefault(string key = "new_map")
        {
            var document = new CmapDocument { Key = key };
            document.Layers.Add(new CmapLayer { Name = "main", IsKeyLayer = true });
            return document;
        }

        /// <summary>Parses .cmap XML text and fully validates it.</summary>
        public static CmapDocument Parse(string xml, string sourceName = ".cmap")
        {
            if (string.IsNullOrWhiteSpace(xml))
                throw new CmapFormatException(sourceName + " is empty.");

            try
            {
                using (var text = new StringReader(xml))
                using (var reader = XmlReader.Create(text, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                }))
                {
                    return Read(XDocument.Load(reader, LoadOptions.SetLineInfo), sourceName);
                }
            }
            catch (CmapFormatException)
            {
                throw;
            }
            catch (Exception ex) when (ex is XmlException || ex is InvalidOperationException || ex is FormatException || ex is OverflowException)
            {
                throw new CmapFormatException(sourceName + ": " + ex.Message, ex);
            }
        }

        /// <summary>Reads and parses a .cmap from a UTF-8 file, with the same rules as <see cref="Parse"/>.</summary>
        public static CmapDocument Load(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("A .cmap path is required.", nameof(path));
            return Parse(File.ReadAllText(path, Encoding.UTF8), path);
        }

        /// <summary>Turns the document into .cmap XML text, ending with a newline.</summary>
        public string ToXml()
        {
            Validate();
            var root = new XElement("cmap",
                new XAttribute("version", Version),
                new XAttribute("key", Key),
                new XAttribute("width", Width),
                new XAttribute("height", Height),
                new XAttribute("background", NormalizeColor(Background)));

            if (!string.IsNullOrEmpty(Comment))
                root.Add(new XAttribute("comment", Comment));

            if (CspKeys.Count != 0 || CspExpectedCount != 0)
            {
                var csp = new XElement("csp", new XAttribute("expected", CspExpectedCount));
                foreach (string key in CspKeys) csp.Add(new XElement("key", new XAttribute("value", key)));
                root.Add(csp);
            }
            if (EditorAdditional.Count != 0)
            {
                var additional = new XElement("editorAdditional");
                foreach (string value in EditorAdditional)
                    additional.Add(new XElement("value", new XAttribute("text", value)));
                root.Add(additional);
            }
            if (MeshRects.Count != 0)
            {
                var rects = new XElement("meshRects");
                foreach (CmapMeshRect rect in MeshRects)
                {
                    rects.Add(new XElement("rect", new XAttribute("index", rect.Index),
                        new XAttribute("x", F(rect.X)), new XAttribute("y", F(rect.Y)),
                        new XAttribute("width", F(rect.Width)), new XAttribute("height", F(rect.Height))));
                }
                root.Add(rects);
            }

            if (!string.IsNullOrEmpty(Script))
                root.Add(Script.Contains("]]>") ? new XElement("script", Script) : new XElement("script", new XCData(Script)));

            var layers = new XElement("layers");
            foreach (CmapLayer layer in Layers)
            {
                var layerNode = new XElement("layer",
                    new XAttribute("name", layer.Name),
                    new XAttribute("key", layer.IsKeyLayer),
                    new XAttribute("color", NormalizeColor(layer.Color)));
                if (!string.IsNullOrEmpty(layer.Comment))
                    layerNode.Add(new XAttribute("comment", layer.Comment));

                foreach (CmapElement element in layer.Elements)
                {
                    string name = ElementName(element.Kind);
                    var node = new XElement(name);
                    if (element.Kind == CmapElementKind.Chip || element.Kind == CmapElementKind.Picture)
                    {
                        node.Add(new XAttribute("image", element.Image),
                            new XAttribute("rotation", element.Rotation),
                            new XAttribute("flip", element.Flip),
                            new XAttribute("opacity", element.Opacity));
                        if (element.PatternId != 0) node.Add(new XAttribute("pattern", element.PatternId));
                    }
                    else if (element.Kind == CmapElementKind.LabelPoint)
                    {
                        node.Add(new XAttribute("key", element.Key),
                            new XAttribute("width", F(element.Width)), new XAttribute("height", F(element.Height)),
                            new XAttribute("focusX", F(element.FocusX)), new XAttribute("focusY", F(element.FocusY)));
                        if (!string.IsNullOrEmpty(element.Command)) node.Add(new XAttribute("command", element.Command));
                        if (!string.IsNullOrEmpty(element.Comment)) node.Add(new XAttribute("comment", element.Comment));
                    }
                    else if (element.Kind == CmapElementKind.Gradation)
                    {
                        node.Add(new XAttribute("key", element.Key),
                            new XAttribute("width", F(element.Width)), new XAttribute("height", F(element.Height)),
                            new XAttribute("order", element.Order), new XAttribute("direction", element.Direction),
                            new XAttribute("startColor", NormalizeColor(element.StartColor)),
                            new XAttribute("endColor", NormalizeColor(element.EndColor)));
                        if (element.Direction == 13)
                        {
                            node.Add(new XAttribute("columns", element.SlicerColumns));
                            if (element.SlicerColumns > 0)
                            {
                                node.Add(new XAttribute("rows", element.SlicerRows),
                                    new XAttribute("internalX", FloatList(element.InternalX)),
                                    new XAttribute("internalY", FloatList(element.InternalY)),
                                    new XAttribute("levels", FloatList(element.Levels)));
                            }
                        }
                    }
                    else if (element.Kind == CmapElementKind.SubMap)
                    {
                        node.Add(new XAttribute("target", element.TargetMap),
                            new XAttribute("baseX", F(element.BaseX)), new XAttribute("baseY", F(element.BaseY)),
                            new XAttribute("scaleX", F(element.ScaleX)), new XAttribute("scaleY", F(element.ScaleY)),
                            new XAttribute("scrollX", F(element.ScrollX)), new XAttribute("scrollY", F(element.ScrollY)),
                            new XAttribute("order", element.Order), new XAttribute("repeatX", element.RepeatX),
                            new XAttribute("repeatY", element.RepeatY), new XAttribute("intervalX", F(element.IntervalX)),
                            new XAttribute("intervalY", F(element.IntervalY)), new XAttribute("cameraLength", F(element.CameraLength)));
                    }
                    else
                    {
                        node.Add(new XAttribute("thickness", element.Thickness));
                        foreach (CmapJointPoint point in element.Points)
                        {
                            var pointNode = new XElement("point", new XAttribute("x", F(point.X)), new XAttribute("y", F(point.Y)));
                            if (!string.IsNullOrEmpty(point.ChipId)) pointNode.Add(new XAttribute("chip", point.ChipId));
                            node.Add(pointNode);
                        }
                    }
                    node.Add(new XAttribute("x", F(element.X)), new XAttribute("y", F(element.Y)),
                        new XAttribute("visualWidth", F(element.VisualWidth)),
                        new XAttribute("visualHeight", F(element.VisualHeight)),
                        new XAttribute("color", NormalizeColor(element.Color)));
                    if (!string.IsNullOrEmpty(element.Id))
                        node.Add(new XAttribute("id", element.Id));
                    if (!string.IsNullOrEmpty(element.Label))
                        node.Add(new XAttribute("label", element.Label));
                    layerNode.Add(node);
                }
                layers.Add(layerNode);
            }
            root.Add(layers);

            return new XDocument(new XDeclaration("1.0", "utf-8", null), root)
                .ToString(SaveOptions.None) + Environment.NewLine;
        }

        /// <summary>Saves the document to a file (UTF-8, no BOM).</summary>
        public void Save(string path)
        {
            // Write a temporary file first and swap it in: if writing fails halfway, the old file stays intact instead of being truncated.
            string temp = path + ".tmp";
            File.WriteAllText(temp, ToXml(), new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Replace(temp, path, null);
            }
            else
            {
                File.Move(temp, path);
            }
        }

        /// <summary>Checks whether the document is valid (version, key, size, colors, layers, elements, joint references, etc.).</summary>
        public void Validate()
        {
            if (Version != CurrentVersion)
                throw new CmapFormatException("Unsupported .cmap version " + Version + "; expected " + CurrentVersion + ".");
            if (string.IsNullOrWhiteSpace(Key))
                throw new CmapFormatException("Map key cannot be empty.");
            if (!MapFormat.IsSafeMapKey(Key))
                throw new CmapFormatException("Map key may contain only ASCII letters, digits, underscores, dots or hyphens, and may not begin with a dot.");
            if (MapFormat.ExceedsUtf8ByteLimit(Key, MapFormat.MaxPascalStringBytes))
                throw new CmapFormatException("Map key exceeds 255 UTF-8 bytes.");
            if (!MapFormat.IsValidDimensionPixels(Width) || !MapFormat.IsValidDimensionPixels(Height))
                throw new CmapFormatException("Map width/height is outside the TMAP u16 pixel range.");
            if (MapFormat.ExceedsUtf8ByteLimit(Comment, MapFormat.MaxLongStringBytes))
                throw new CmapFormatException("Map comment exceeds 65535 UTF-8 bytes.");
            NormalizeColor(Background);
            if (CspExpectedCount < 0 || CspExpectedCount > byte.MaxValue
                || CspKeys.Count > byte.MaxValue || EditorAdditional.Count > byte.MaxValue
                || MeshRects.Count > byte.MaxValue)
                throw new CmapFormatException("TMAP header collections/counts may contain at most 255 entries.");
            foreach (string key in CspKeys) RequirePascalValue(key, "CSP key");
            foreach (string value in EditorAdditional) RequirePascalValue(value, "Editor additional value");
            foreach (CmapMeshRect rect in MeshRects)
            {
                if (rect.Index < 0 || rect.Index > byte.MaxValue || !Finite(rect.X) || !Finite(rect.Y)
                    || !Finite(rect.Width) || !Finite(rect.Height))
                    throw new CmapFormatException("Mesh rectangle values are outside TMAP limits.");
            }
            if (Layers.Count == 0)
                throw new CmapFormatException("A .cmap must contain at least one layer.");
            if (Layers.Count(layer => layer.IsKeyLayer) != 1)
                throw new CmapFormatException("A .cmap must contain exactly one key layer.");

            var ids = new Dictionary<string, CmapElementKind>(StringComparer.Ordinal);
            var jointReferences = new List<string>();
            foreach (CmapLayer layer in Layers)
            {
                if (string.IsNullOrWhiteSpace(layer.Name))
                    throw new CmapFormatException("Layer name cannot be empty.");
                if (MapFormat.ExceedsUtf8ByteLimit(layer.Name, MapFormat.MaxPascalStringBytes))
                    throw new CmapFormatException("Layer name exceeds 255 UTF-8 bytes: " + layer.Name + ".");
                if (MapFormat.ExceedsUtf8ByteLimit(layer.Comment, MapFormat.MaxLongStringBytes))
                    throw new CmapFormatException("Layer comment exceeds 65535 UTF-8 bytes: " + layer.Name + ".");
                NormalizeColor(layer.Color);
                foreach (CmapElement element in layer.Elements)
                {
                    if (!string.IsNullOrEmpty(element.Id))
                    {
                        if (ids.ContainsKey(element.Id))
                            throw new CmapFormatException("Duplicate element id: " + element.Id + ".");
                        ids.Add(element.Id, element.Kind);
                    }
                    if (!Finite(element.X) || !Finite(element.Y))
                        throw new CmapFormatException("Element coordinates must be finite.");
                    if (!Finite(element.VisualWidth) || !Finite(element.VisualHeight)
                        || element.VisualWidth <= 0 || element.VisualHeight <= 0)
                        throw new CmapFormatException("visualWidth and visualHeight must be positive.");
                    NormalizeColor(element.Color);
                    ValidateElement(element, jointReferences);
                }
            }
            foreach (string chipId in jointReferences)
            {
                if (!ids.TryGetValue(chipId, out CmapElementKind kind))
                    throw new CmapFormatException("Joint references an unknown put id: " + chipId + ".");
                if (kind != CmapElementKind.Chip && kind != CmapElementKind.Picture)
                    throw new CmapFormatException("Joint reference must target a chip or picture, not " + kind + ": " + chipId + ".");
            }
        }

        private void ValidateElement(CmapElement element, List<string> jointReferences)
        {
            if (element.Kind == CmapElementKind.Chip || element.Kind == CmapElementKind.Picture)
            {
                if (string.IsNullOrWhiteSpace(element.Image))
                    throw new CmapFormatException("Every chip/picture must specify an image source.");
                if (CmapImageSource.IsModImage(element.Image))
                {
                    if (element.Kind != CmapElementKind.Picture)
                        throw new CmapFormatException("Mod image " + element.Image + " can only be placed as a picture, not a chip.");
                    if (!CmapImageSource.TryGetModPath(element.Image, out _, out string imageError))
                        throw new CmapFormatException(imageError);
                }
                if (!MapFormat.IsValidOpacity(element.Opacity))
                    throw new CmapFormatException("Element opacity must be between 0 and 100.");
                if (!MapFormat.IsValidRotation(element.Rotation))
                    throw new CmapFormatException("Element rotation exceeds the TMAP i16 range.");
                if (element.Flip && element.Opacity == 0)
                    throw new CmapFormatException("TMAP cannot encode a flipped element at exactly 0% opacity.");
                return;
            }

            if (element.Kind == CmapElementKind.LabelPoint || element.Kind == CmapElementKind.Gradation)
            {
                RequirePascalValue(element.Key, element.Kind + " key");
                RequireRect(element);
            }
            if (element.Kind == CmapElementKind.LabelPoint)
            {
                if (!Finite(element.FocusX) || !Finite(element.FocusY))
                    throw new CmapFormatException("Label point focus must be finite.");
                RequireLongValue(element.Command, "Label point command");
                RequireLongValue(element.Comment, "Label point comment");
            }
            else if (element.Kind == CmapElementKind.Gradation)
            {
                if (element.Order < 0 || element.Order > 6 || element.Direction < 0 || element.Direction > 13)
                    throw new CmapFormatException("Gradation order/direction is outside TMAP v4.");
                NormalizeColor(element.StartColor);
                NormalizeColor(element.EndColor);
                ValidateSlicer(element);
            }
            else if (element.Kind == CmapElementKind.SubMap)
            {
                RequirePascalValue(element.TargetMap, "Sub-map target");
                if (element.Order < 0 || element.Order > 3 || element.RepeatX < 0 || element.RepeatX > byte.MaxValue
                    || element.RepeatY < 0 || element.RepeatY > byte.MaxValue)
                    throw new CmapFormatException("Sub-map order/repeat is outside TMAP v4.");
                float[] values = { element.BaseX, element.BaseY, element.ScaleX, element.ScaleY, element.ScrollX,
                    element.ScrollY, element.IntervalX, element.IntervalY, element.CameraLength };
                if (values.Any(value => !Finite(value)))
                    throw new CmapFormatException("Sub-map transform values must be finite.");
            }
            else if (element.Kind == CmapElementKind.Joint)
            {
                if (element.Thickness < 0 || element.Thickness > byte.MaxValue || element.Points.Count > byte.MaxValue)
                    throw new CmapFormatException("Joint thickness/point count is outside TMAP v4.");
                foreach (CmapJointPoint point in element.Points)
                {
                    if (!Finite(point.X) || !Finite(point.Y))
                        throw new CmapFormatException("Joint point coordinates must be finite.");
                    if (!string.IsNullOrEmpty(point.ChipId)) jointReferences.Add(point.ChipId);
                }
            }
        }

        private static void RequireRect(CmapElement element)
        {
            if (!Finite(element.Width) || !Finite(element.Height) || element.Width < 0 || element.Height < 0)
                throw new CmapFormatException(element.Kind + " width/height must be finite and non-negative.");
            double[] pixels = { element.X * MapFormat.CellPixels, element.Y * MapFormat.CellPixels,
                element.Width * MapFormat.CellPixels, element.Height * MapFormat.CellPixels };
            if (pixels.Any(value => value < short.MinValue || value > short.MaxValue))
                throw new CmapFormatException(element.Kind + " rectangle is outside the TMAP i16 pixel range.");
        }

        private static void ValidateSlicer(CmapElement element)
        {
            if (element.Direction != 13)
            {
                if (element.SlicerColumns != 0 || element.SlicerRows != 0 || element.InternalX.Count != 0
                    || element.InternalY.Count != 0 || element.Levels.Count != 0)
                    throw new CmapFormatException("Only SLICER gradations may contain slicer data.");
                return;
            }
            if (element.SlicerColumns < 0 || element.SlicerColumns > byte.MaxValue
                || element.SlicerRows < 0 || element.SlicerRows > byte.MaxValue)
                throw new CmapFormatException("Slicer rows/columns are outside TMAP v4.");
            if (element.SlicerColumns == 0)
            {
                if (element.SlicerRows != 0 || element.InternalX.Count != 0 || element.InternalY.Count != 0 || element.Levels.Count != 0)
                    throw new CmapFormatException("An empty slicer cannot contain rows or samples.");
                return;
            }
            if (element.SlicerColumns < 2 || element.SlicerRows < 2
                || element.InternalX.Count != element.SlicerColumns - 2
                || element.InternalY.Count != element.SlicerRows - 2
                || element.Levels.Count != element.SlicerColumns * element.SlicerRows)
                throw new CmapFormatException("Slicer sample counts do not match rows/columns.");
            if (element.InternalX.Concat(element.InternalY).Concat(element.Levels).Any(value => !Finite(value)))
                throw new CmapFormatException("Slicer samples must be finite.");
        }

        private static void RequirePascalValue(string value, string what)
        {
            if (string.IsNullOrEmpty(value) || MapFormat.ExceedsUtf8ByteLimit(value, MapFormat.MaxPascalStringBytes))
                throw new CmapFormatException(what + " must contain 1..255 UTF-8 bytes.");
        }

        private static void RequireLongValue(string value, string what)
        {
            if (MapFormat.ExceedsUtf8ByteLimit(value ?? "", MapFormat.MaxLongStringBytes))
                throw new CmapFormatException(what + " exceeds 65535 UTF-8 bytes.");
        }

        /// <summary>Normalizes a color to uppercase <c>#RRGGBB</c> or <c>#RRGGBBAA</c>; <c>#</c> is optional and surrounding whitespace is trimmed.</summary>
        public static string NormalizeColor(string value)
        {
            string text = (value ?? "").Trim();
            if (text.StartsWith("#", StringComparison.Ordinal))
                text = text.Substring(1);
            if (text.Length != 6 && text.Length != 8)
                throw new CmapFormatException("Color must be #RRGGBB or #RRGGBBAA: " + value + ".");
            for (int i = 0; i < text.Length; i++)
            {
                if (!Uri.IsHexDigit(text[i]))
                    throw new CmapFormatException("Color contains a non-hex character: " + value + ".");
            }
            return "#" + text.ToUpperInvariant();
        }

        private static CmapDocument Read(XDocument xml, string sourceName)
        {
            XElement root = xml.Root;
            if (root == null || root.Name.LocalName != "cmap")
                throw Error(root, sourceName, "Root element must be <cmap>.");

            var document = new CmapDocument
            {
                Version = Int(root, "version", CurrentVersion),
                Key = Required(root, "key", sourceName),
                Width = Int(root, "width", 32),
                Height = Int(root, "height", 18),
                Background = String(root, "background", "#F5FFEE"),
                Comment = String(root, "comment", ""),
            };

            XElement cspNode = root.Elements().FirstOrDefault(x => x.Name.LocalName == "csp");
            if (cspNode != null)
            {
                document.CspExpectedCount = Int(cspNode, "expected", 0);
                foreach (XElement key in cspNode.Elements().Where(x => x.Name.LocalName == "key"))
                    document.CspKeys.Add(Required(key, "value", sourceName));
            }
            XElement scriptNode = root.Elements().FirstOrDefault(x => x.Name.LocalName == "script");
            if (scriptNode != null)
                document.Script = scriptNode.Value;
            XElement additionalNode = root.Elements().FirstOrDefault(x => x.Name.LocalName == "editorAdditional");
            if (additionalNode != null)
                foreach (XElement value in additionalNode.Elements().Where(x => x.Name.LocalName == "value"))
                    document.EditorAdditional.Add(String(value, "text", ""));
            XElement meshNode = root.Elements().FirstOrDefault(x => x.Name.LocalName == "meshRects");
            if (meshNode != null)
            {
                foreach (XElement rect in meshNode.Elements().Where(x => x.Name.LocalName == "rect"))
                {
                    document.MeshRects.Add(new CmapMeshRect
                    {
                        Index = Int(rect, "index", 0), X = Float(rect, "x", 0), Y = Float(rect, "y", 0),
                        Width = Float(rect, "width", 0), Height = Float(rect, "height", 0),
                    });
                }
            }

            XElement layersNode = root.Elements().FirstOrDefault(x => x.Name.LocalName == "layers");
            IEnumerable<XElement> layerNodes = layersNode == null
                ? root.Elements().Where(x => x.Name.LocalName == "layer")
                : layersNode.Elements().Where(x => x.Name.LocalName == "layer");
            foreach (XElement layerNode in layerNodes)
            {
                var layer = new CmapLayer
                {
                    Name = Required(layerNode, "name", sourceName),
                    IsKeyLayer = Bool(layerNode, "key", false),
                    Color = String(layerNode, "color", "#7F7F7F"),
                    Comment = String(layerNode, "comment", ""),
                };
                foreach (XElement node in layerNode.Elements())
                {
                    CmapElementKind kind;
                    if (node.Name.LocalName == "chip") kind = CmapElementKind.Chip;
                    else if (node.Name.LocalName == "picture") kind = CmapElementKind.Picture;
                    else if (node.Name.LocalName == "labelPoint") kind = CmapElementKind.LabelPoint;
                    else if (node.Name.LocalName == "gradation") kind = CmapElementKind.Gradation;
                    else if (node.Name.LocalName == "subMap") kind = CmapElementKind.SubMap;
                    else if (node.Name.LocalName == "joint") kind = CmapElementKind.Joint;
                    else continue;

                    var element = new CmapElement
                    {
                        Kind = kind,
                        Id = String(node, "id", ""),
                        Image = String(node, "image", ""),
                        X = Float(node, "x", 0),
                        Y = Float(node, "y", 0),
                        Rotation = Int(node, "rotation", 0),
                        Flip = Bool(node, "flip", false),
                        Opacity = Int(node, "opacity", 100),
                        PatternId = UInt(node, "pattern", 0),
                        Key = String(node, "key", ""),
                        Width = Float(node, "width", 1),
                        Height = Float(node, "height", 1),
                        // Defaults to -1 (rectangle center) when omitted, the same value the editor uses for new markers; always written on save.
                        FocusX = Float(node, "focusX", -1),
                        FocusY = Float(node, "focusY", -1),
                        Command = String(node, "command", ""),
                        Comment = String(node, "comment", ""),
                        Order = Int(node, "order", 0),
                        Direction = Int(node, "direction", 0),
                        StartColor = String(node, "startColor", "#FFFFFFFF"),
                        EndColor = String(node, "endColor", "#FFFFFF00"),
                        SlicerColumns = Int(node, "columns", 0),
                        SlicerRows = Int(node, "rows", 0),
                        TargetMap = String(node, "target", ""),
                        BaseX = Float(node, "baseX", 0),
                        BaseY = Float(node, "baseY", 0),
                        ScaleX = Float(node, "scaleX", 1),
                        ScaleY = Float(node, "scaleY", 1),
                        ScrollX = Float(node, "scrollX", 0),
                        ScrollY = Float(node, "scrollY", 0),
                        RepeatX = Int(node, "repeatX", 0),
                        RepeatY = Int(node, "repeatY", 0),
                        IntervalX = Float(node, "intervalX", 0),
                        IntervalY = Float(node, "intervalY", 0),
                        CameraLength = Float(node, "cameraLength", 0),
                        Thickness = Int(node, "thickness", 1),
                        VisualWidth = Float(node, "visualWidth", 1),
                        VisualHeight = Float(node, "visualHeight", 1),
                        Color = String(node, "color", DefaultElementColor(kind)),
                        Label = String(node, "label", ""),
                    };
                    AddFloatList(element.InternalX, String(node, "internalX", ""));
                    AddFloatList(element.InternalY, String(node, "internalY", ""));
                    AddFloatList(element.Levels, String(node, "levels", ""));
                    foreach (XElement point in node.Elements().Where(x => x.Name.LocalName == "point"))
                    {
                        element.Points.Add(new CmapJointPoint
                        {
                            X = Float(point, "x", 0), Y = Float(point, "y", 0), ChipId = String(point, "chip", ""),
                        });
                    }
                    layer.Elements.Add(element);
                }
                document.Layers.Add(layer);
            }

            document.Validate();
            return document;
        }

        private static string Required(XElement node, string name, string source)
        {
            XAttribute attr = node.Attribute(name);
            if (attr == null || string.IsNullOrWhiteSpace(attr.Value))
                throw Error(node, source, "Missing required attribute '" + name + "'.");
            return attr.Value.Trim();
        }

        private static string String(XElement node, string name, string fallback)
            => node.Attribute(name)?.Value ?? fallback;

        private static int Int(XElement node, string name, int fallback)
        {
            string value = node.Attribute(name)?.Value;
            return string.IsNullOrWhiteSpace(value) ? fallback : int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        private static uint UInt(XElement node, string name, uint fallback)
        {
            string value = node.Attribute(name)?.Value;
            return string.IsNullOrWhiteSpace(value) ? fallback : uint.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        private static float Float(XElement node, string name, float fallback)
        {
            string value = node.Attribute(name)?.Value;
            return string.IsNullOrWhiteSpace(value) ? fallback : float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static bool Bool(XElement node, string name, bool fallback)
        {
            string value = node.Attribute(name)?.Value;
            return string.IsNullOrWhiteSpace(value) ? fallback : bool.Parse(value);
        }

        private static void AddFloatList(ICollection<float> target, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            foreach (string item in value.Split(','))
                target.Add(float.Parse(item.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture));
        }

        private static string DefaultElementColor(CmapElementKind kind)
        {
            switch (kind)
            {
                case CmapElementKind.Chip: return "#5B6477";
                case CmapElementKind.Picture: return "#B68A5A";
                case CmapElementKind.LabelPoint: return "#4B9B77";
                case CmapElementKind.Gradation: return "#8874B8AA";
                case CmapElementKind.SubMap: return "#4A83A8";
                case CmapElementKind.Joint: return "#E0A048";
                default: return "#7F7F7F";
            }
        }

        private static string F(float value)
        {
            string text = value.ToString("0.#########", CultureInfo.InvariantCulture);

            // Values with absolute value below about 5e-10 are written as "0" in this format and read back as 0, so values required to be above 0, like visualWidth, would fail to open next time;
            // such values use "R" instead (scientific notation; Float and AddFloatList read with NumberStyles.Float, which accepts exponents).
            return value != 0 && float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture) == 0
                ? value.ToString("R", CultureInfo.InvariantCulture)
                : text;
        }

        private static string FloatList(IEnumerable<float> values)
            => string.Join(",", values.Select(F));

        private static string ElementName(CmapElementKind kind)
        {
            switch (kind)
            {
                case CmapElementKind.Chip: return "chip";
                case CmapElementKind.Picture: return "picture";
                case CmapElementKind.LabelPoint: return "labelPoint";
                case CmapElementKind.Gradation: return "gradation";
                case CmapElementKind.SubMap: return "subMap";
                case CmapElementKind.Joint: return "joint";
                default: throw new CmapFormatException("Unknown .cmap element kind: " + kind + ".");
            }
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static CmapFormatException Error(XObject node, string source, string message)
        {
            var line = node as IXmlLineInfo;
            string at = line != null && line.HasLineInfo() ? " (line " + line.LineNumber + ")" : "";
            return new CmapFormatException(source + at + ": " + message);
        }
    }

    /// <summary>A layer, mapped to the <c>layer</c> element in .cmap.</summary>
    public sealed class CmapLayer
    {
        /// <summary>Layer name.</summary>
        public string Name { get; set; } = "layer";
        /// <summary>Whether this is the main layer.</summary>
        public bool IsKeyLayer { get; set; }
        /// <summary>Layer color.</summary>
        public string Color { get; set; } = "#7F7F7F";
        /// <summary>Layer comment.</summary>
        public string Comment { get; set; } = "";
        /// <summary>Elements in the layer, in file order.</summary>
        public List<CmapElement> Elements { get; } = new List<CmapElement>();
    }

    /// <summary>Element kind; decides the element name in .cmap (such as <c>chip</c>) and which fields of <see cref="CmapElement"/> apply.</summary>
    public enum CmapElementKind
    {
        /// <summary>Chip, mapped to the <c>chip</c> element.</summary>
        Chip,
        /// <summary>Picture, mapped to the <c>picture</c> element.</summary>
        Picture,
        /// <summary>Marker, mapped to the <c>labelPoint</c> element; written as a TMAP LP entry.</summary>
        LabelPoint,
        /// <summary>Gradation, mapped to the <c>gradation</c> element; written as a TMAP GRD entry.</summary>
        Gradation,
        /// <summary>Sub-map, mapped to the <c>subMap</c> element; written as a TMAP SM entry.</summary>
        SubMap,
        /// <summary>Joint, mapped to the <c>joint</c> element.</summary>
        Joint,
    }

    /// <summary>An element in a layer.</summary>
    public sealed class CmapElement
    {
        /// <summary>Element kind, which decides which of the fields below apply.</summary>
        public CmapElementKind Kind { get; set; }
        /// <summary>Element id, mapped to the <c>id</c> attribute, unique within a map; an empty string means no id.</summary>
        public string Id { get; set; } = "";
        /// <summary>Image source of the element.</summary>
        public string Image { get; set; } = "";
        /// <summary>Element X, mapped to the <c>x</c> attribute, in tiles.</summary>
        public float X { get; set; }
        /// <summary>Element Y, mapped to the <c>y</c> attribute, in tiles.</summary>
        public float Y { get; set; }
        /// <summary>Element rotation, mapped to the <c>rotation</c> attribute.</summary>
        public int Rotation { get; set; }
        /// <summary>Whether the element is flipped, mapped to the <c>flip</c> attribute.</summary>
        public bool Flip { get; set; }
        /// <summary>Element opacity, mapped to the <c>opacity</c> attribute, 0 to 100; defaults to 100.</summary>
        public int Opacity { get; set; } = 100;
        /// <summary>Element pattern number, mapped to the <c>pattern</c> attribute (not written when 0); see <see cref="MapElementDraft.PatternId"/>.</summary>
        public uint PatternId { get; set; }

        // LP and GRD share Key, Width and Height; FocusX/FocusY, Command and Comment are LP only.
        /// <summary>Key of the marker or gradation.</summary>
        public string Key { get; set; } = "";
        /// <summary>Element width, mapped to the <c>width</c> attribute, in tiles, not negative; defaults to 1.</summary>
        public float Width { get; set; } = 1;
        /// <summary>Element height, mapped to the <c>height</c> attribute, in tiles, not negative; defaults to 1.</summary>
        public float Height { get; set; } = 1;
        /// <summary>X of the marker's focus, mapped to the <c>focusX</c> attribute; same meaning as <see cref="FocusY"/>.</summary>
        public float FocusX { get; set; }
        /// <summary>Y of the marker's focus.</summary>
        public float FocusY { get; set; }
        /// <summary>Marker command, mapped to the <c>command</c> attribute; at most 65535 bytes (UTF-8).</summary>
        public string Command { get; set; } = "";
        /// <summary>Marker comment, mapped to the <c>comment</c> attribute; at most 65535 bytes (UTF-8).</summary>
        public string Comment { get; set; } = "";

        // Fields used by GRD (Order is also used by SM).
        /// <summary>Element draw order, mapped to the <c>order</c> attribute.</summary>
        public int Order { get; set; }
        /// <summary>Gradation direction, mapped to the <c>direction</c> attribute, 0 to 13; see <see cref="MapGradationDirection"/>.</summary>
        public int Direction { get; set; }
        /// <summary>Gradation start color, mapped to the <c>startColor</c> attribute; defaults to <c>#FFFFFFFF</c>.</summary>
        public string StartColor { get; set; } = "#FFFFFFFF";
        /// <summary>Gradation end color, mapped to the <c>endColor</c> attribute; defaults to <c>#FFFFFF00</c>.</summary>
        public string EndColor { get; set; } = "#FFFFFF00";
        /// <summary>Number of columns of a sliced gradation.</summary>
        public int SlicerColumns { get; set; }
        /// <summary>Number of rows of a sliced gradation.</summary>
        public int SlicerRows { get; set; }
        /// <summary>Inner X boundaries of the slices.</summary>
        public List<float> InternalX { get; } = new List<float>();
        /// <summary>Inner Y boundaries of the slices.</summary>
        public List<float> InternalY { get; } = new List<float>();
        /// <summary>Values of each slice cell.</summary>
        public List<float> Levels { get; } = new List<float>();

        // Fields used by SM.
        /// <summary>Target map key of the sub-map, mapped to the <c>target</c> attribute.</summary>
        public string TargetMap { get; set; } = "";
        /// <summary>Sub-map X base.</summary>
        public float BaseX { get; set; }
        /// <summary>Sub-map Y base.</summary>
        public float BaseY { get; set; }
        /// <summary>Sub-map X scale.</summary>
        public float ScaleX { get; set; } = 1;
        /// <summary>Sub-map Y scale.</summary>
        public float ScaleY { get; set; } = 1;
        /// <summary>Sub-map X scroll.</summary>
        public float ScrollX { get; set; }
        /// <summary>Sub-map Y scroll.</summary>
        public float ScrollY { get; set; }
        /// <summary>How many copies of the sub-map are tiled horizontally, mapped to the <c>repeatX</c> attribute; sub-maps only.</summary>
        public int RepeatX { get; set; }
        /// <summary>How many copies of the sub-map are tiled vertically, mapped to the <c>repeatY</c> attribute; sub-maps only.</summary>
        public int RepeatY { get; set; }
        /// <summary>Spacing between horizontally adjacent copies, mapped to the <c>intervalX</c> attribute; sub-maps only.</summary>
        public float IntervalX { get; set; }
        /// <summary>Spacing between vertically adjacent copies, mapped to the <c>intervalY</c> attribute; sub-maps only.</summary>
        public float IntervalY { get; set; }
        /// <summary>Sub-map camera length.</summary>
        public float CameraLength { get; set; }

        // Fields used by JOINT.
        /// <summary>Joint line thickness.</summary>
        public int Thickness { get; set; } = 1;
        /// <summary>Points on the joint, mapped to <c>point</c> child elements; at most 255 per joint.</summary>
        public List<CmapJointPoint> Points { get; } = new List<CmapJointPoint>();

        /// <summary>Width shown in the editor, in tiles, mapped to the <c>visualWidth</c> attribute; must be greater than 0. Only for display in the editor without game assets; the actual size in TMAP is still decided by the chip definition that image points to.</summary>
        public float VisualWidth { get; set; } = 1;
        /// <summary>Height shown in the editor.</summary>
        public float VisualHeight { get; set; } = 1;
        /// <summary>Element color.</summary>
        public string Color { get; set; } = "#5B6477";
        /// <summary>Label text shown in the editor, mapped to the <c>label</c> attribute; not written to TMAP.</summary>
        public string Label { get; set; } = "";
    }

    /// <summary>A mesh rectangle in the TMAP header, mapped to the <c>rect</c> element under <c>meshRects</c>.</summary>
    public sealed class CmapMeshRect
    {
        /// <summary>Mesh rectangle index.</summary>
        public int Index { get; set; }
        /// <summary>Mesh rectangle X.</summary>
        public float X { get; set; }
        /// <summary>Mesh rectangle Y.</summary>
        public float Y { get; set; }
        /// <summary>Mesh rectangle width.</summary>
        public float Width { get; set; }
        /// <summary>Mesh rectangle height.</summary>
        public float Height { get; set; }
    }

    /// <summary>A point on a joint, mapped to the <c>point</c> element under <c>joint</c>.</summary>
    public sealed class CmapJointPoint
    {
        /// <summary>X of the joint point.</summary>
        public float X { get; set; }
        /// <summary>Y of the joint point.</summary>
        public float Y { get; set; }
        /// <summary>Id of the bound chip or picture, mapped to the <c>chip</c> attribute; an empty string means not bound.</summary>
        public string ChipId { get; set; } = "";
    }

    /// <summary>
    /// Mod image in an image string: <c>res:</c> plus a path relative to the mod resource folder (<c>Res/</c> in the mod package, <c>Res\</c> in the project), e.g. <c>res:MapImages/sign.png</c>.
    /// Only usable as a picture; supports .png, .jpg, .jpeg.
    /// </summary>
    public static class CmapImageSource
    {
        public const string ModPrefix = "res:";

        /// <summary>Maximum width/height (pixels). Images go into the vanilla chip atlas, and large ones would make the atlas very large.</summary>
        public const int MaxModImageSize = 2048;

        private static readonly string[] Extensions = { ".png", ".jpg", ".jpeg" };

        public static bool IsModImage(string image) => image != null && image.StartsWith(ModPrefix, StringComparison.Ordinal);

        /// <summary>Gets the relative path after <c>res:</c>, with separators normalized to '/'. Returns false when invalid (empty, absolute path, contains .., wrong extension, etc.), with the reason in <paramref name="error"/>.</summary>
        public static bool TryGetModPath(string image, out string path, out string error)
        {
            path = "";
            error = "";
            if (!IsModImage(image))
            {
                error = "Not a mod image (it must start with '" + ModPrefix + "').";
                return false;
            }

            string raw = image.Substring(ModPrefix.Length).Replace('\\', '/');
            if (raw.Length == 0 || raw[0] == '/' || raw.IndexOf(':') >= 0 || raw.IndexOf('#') >= 0 || raw.Any(char.IsControl))
            {
                error = "'" + image + "' must be a path relative to the mod's Res folder, like res:MapImages/sign.png.";
                return false;
            }
            foreach (string segment in raw.Split('/'))
            {
                if (segment.Length == 0 || segment == "." || segment == ".." || segment.Trim().Length != segment.Length)
                {
                    error = "'" + image + "' has an empty, '.', '..' or space-padded folder name.";
                    return false;
                }
            }
            string extension = Path.GetExtension(raw);
            if (!Extensions.Any(e => string.Equals(e, extension, StringComparison.OrdinalIgnoreCase)))
            {
                error = "'" + image + "' must be a .png, .jpg or .jpeg file.";
                return false;
            }

            path = raw;
            return true;
        }
    }

    public sealed class CmapFormatException : FormatException
    {
        public CmapFormatException(string message) : base(message) { }
        public CmapFormatException(string message, Exception innerException) : base(message, innerException) { }
    }
}
