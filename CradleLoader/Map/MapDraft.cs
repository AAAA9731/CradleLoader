using System.Collections.Generic;

namespace CradleLoader.Map
{
    /// <summary>A complete TMAP v4 map not yet written to disk; width and height in map tiles.</summary>
    public sealed class MapDraft
    {
        readonly List<MapLayerDraft> layers = new();
        readonly List<string> cspKeys = new();
        readonly List<string> editorAdditional = new();
        readonly List<MapMeshRectDraft> meshRects = new();

        /// <summary>Creates a map draft with no layers.</summary>
        public MapDraft(string key, int width, int height)
        {
            Key = key;
            Width = width;
            Height = height;
        }

        /// <summary>Map key, also the file name of the written <c>key.tmap</c>.</summary>
        public string Key { get; }
        /// <summary>Map width.</summary>
        public int Width { get; }
        /// <summary>Map height.</summary>
        public int Height { get; }
        /// <summary>Background color.</summary>
        public MapColor Background { get; set; } = MapColor.DefaultBackground;
        /// <summary>Map comment; the game uses it as this map's Meta.</summary>
        public string Comment { get; set; } = "";
        /// <summary>Expected number of CSP markers in the TMAP header (0 to 255).</summary>
        public byte CspExpectedCount { get; set; }
        /// <summary>Keys in the TMAP header's CSP markers; at most 255, each non-empty and at most 255 bytes (UTF-8).</summary>
        public IList<string> CspKeys => cspKeys;
        /// <summary>Editor extra strings in the TMAP header; at most 255, each non-empty and at most 255 bytes (UTF-8).</summary>
        public IList<string> EditorAdditional => editorAdditional;
        /// <summary>Mesh rectangles in the TMAP header; at most 255.</summary>
        public IList<MapMeshRectDraft> MeshRects => meshRects;
        /// <summary>Layers, from bottom to top.</summary>
        public IReadOnlyList<MapLayerDraft> Layers => layers;

        /// <summary>Adds a layer on top and returns it.</summary>
        public MapLayerDraft AddLayer(string name, bool isKeyLayer = false)
        {
            var layer = new MapLayerDraft(name) { IsKeyLayer = isKeyLayer };
            layers.Add(layer);
            return layer;
        }

        /// <summary>Adds a mesh rectangle to the TMAP header and returns this draft, for chaining.</summary>
        public MapDraft AddMeshRect(byte index, float x, float y, float width, float height)
        {
            meshRects.Add(new MapMeshRectDraft(index, x, y, width, height));
            return this;
        }
    }

    /// <summary>A mesh rectangle in the TMAP header; see <see cref="MapDraft.AddMeshRect"/>.</summary>
    public sealed class MapMeshRectDraft
    {
        /// <summary>Creates a mesh rectangle; see <see cref="MapDraft.AddMeshRect"/> for the parameters.</summary>
        public MapMeshRectDraft(byte index, float x, float y, float width, float height)
        {
            Index = index; X = x; Y = y; Width = width; Height = height;
        }

        /// <summary>Mesh rectangle index.</summary>
        public byte Index { get; }
        /// <summary>Mesh rectangle X.</summary>
        public float X { get; }
        /// <summary>Mesh rectangle Y.</summary>
        public float Y { get; }
        /// <summary>Mesh rectangle width.</summary>
        public float Width { get; }
        /// <summary>Mesh rectangle height.</summary>
        public float Height { get; }
    }

    /// <summary>A layer in a new map; the list goes from bottom to top.</summary>
    public sealed class MapLayerDraft
    {
        readonly List<MapElementDraft> elements = new();
        readonly List<MapLabelPointDraft> labelPoints = new();
        readonly List<MapGradationDraft> gradations = new();
        readonly List<MapSubMapDraft> subMaps = new();
        readonly List<MapJointDraft> joints = new();

        internal MapLayerDraft(string name) => Name = name;

        /// <summary>Layer name.</summary>
        public string Name { get; }
        /// <summary>Layer comment.</summary>
        public string Comment { get; set; } = "";
        /// <summary>Whether this is the main layer.</summary>
        public bool IsKeyLayer { get; set; }
        /// <summary>Layer color (written to TMAP as ARGB).</summary>
        public MapColor Color { get; set; } = MapColor.DefaultLayer;
        /// <summary>Chips and pictures, written to TMAP in the order added.</summary>
        public IReadOnlyList<MapElementDraft> Elements => elements;
        /// <summary>Markers.</summary>
        public IReadOnlyList<MapLabelPointDraft> LabelPoints => labelPoints;
        /// <summary>Gradations.</summary>
        public IReadOnlyList<MapGradationDraft> Gradations => gradations;
        /// <summary>Sub-maps.</summary>
        public IReadOnlyList<MapSubMapDraft> SubMaps => subMaps;
        /// <summary>Joints.</summary>
        public IReadOnlyList<MapJointDraft> Joints => joints;

        /// <summary>Adds a chip and returns this layer, for chaining.</summary>
        public MapLayerDraft AddChip(string imageSource, float x, float y, int quarterTurns = 0,
            bool flip = false, int opacityPercent = 100, uint patternId = 0, string id = null)
        {
            AddChipElement(imageSource, x, y, quarterTurns, flip, opacityPercent, patternId, id);
            return this;
        }

        /// <summary>Adds a chip and returns it.</summary>
        public MapElementDraft AddChipElement(string imageSource, float x, float y, int quarterTurns = 0,
            bool flip = false, int opacityPercent = 100, uint patternId = 0, string id = null)
        {
            var value = new MapElementDraft(MapElementKind.Chip, imageSource, x, y,
                quarterTurns, flip, opacityPercent, patternId, id);
            elements.Add(value);
            return value;
        }

        /// <summary>Adds a picture and returns this layer, for chaining.</summary>
        public MapLayerDraft AddPicture(string imageSource, float x, float y, int rotationDegrees = 0,
            bool flip = false, int opacityPercent = 100, uint patternId = 0, string id = null)
        {
            AddPictureElement(imageSource, x, y, rotationDegrees, flip, opacityPercent, patternId, id);
            return this;
        }

        /// <summary>Adds a picture and returns it.</summary>
        public MapElementDraft AddPictureElement(string imageSource, float x, float y, int rotationDegrees = 0,
            bool flip = false, int opacityPercent = 100, uint patternId = 0, string id = null)
        {
            var value = new MapElementDraft(MapElementKind.Picture, imageSource, x, y,
                rotationDegrees, flip, opacityPercent, patternId, id);
            elements.Add(value);
            return value;
        }

        /// <summary>Adds a marker and returns this layer, for chaining.</summary>
        public MapLayerDraft AddLabelPoint(string key, float x, float y, float width, float height,
            float focusX = 0, float focusY = 0, string command = "", string comment = "")
        {
            labelPoints.Add(new MapLabelPointDraft(key, x, y, width, height)
            {
                FocusX = focusX, FocusY = focusY,
                Command = command ?? "", Comment = comment ?? "",
            });
            return this;
        }

        /// <summary>Adds a gradation and returns this layer, for chaining.</summary>
        public MapLayerDraft AddGradation(MapGradationDraft gradation)
        {
            gradations.Add(gradation);
            return this;
        }

        /// <summary>Adds a sub-map and returns this layer, for chaining.</summary>
        public MapLayerDraft AddSubMap(MapSubMapDraft subMap)
        {
            subMaps.Add(subMap);
            return this;
        }

        /// <summary>Adds a joint and returns this layer, for chaining.</summary>
        public MapLayerDraft AddJoint(MapJointDraft joint)
        {
            joints.Add(joint);
            return this;
        }
    }

    /// <summary>Kind of layer element: chip or picture.</summary>
    public enum MapElementKind
    {
        /// <summary>Chip, written as a TMAP <c>CP</c> entry.</summary>
        Chip,
        /// <summary>Picture, written as a TMAP <c>PIC</c> entry.</summary>
        Picture
    }

    /// <summary>A chip or picture in a layer, added with <see cref="MapLayerDraft.AddChip"/> and similar methods.</summary>
    public sealed class MapElementDraft
    {
        internal MapElementDraft(MapElementKind kind, string imageSource, float x, float y,
            int rotation, bool flip, int opacityPercent, uint patternId, string id)
        {
            Kind = kind; ImageSource = imageSource; X = x; Y = y; Rotation = rotation;
            Flip = flip; OpacityPercent = opacityPercent; PatternId = patternId; Id = id ?? "";
        }

        /// <summary>Element kind: chip or picture.</summary>
        public MapElementKind Kind { get; }
        /// <summary>Element id, unique within a map; an empty string means no id.</summary>
        public string Id { get; }
        /// <summary>Image source of the element.</summary>
        public string ImageSource { get; }
        /// <summary>Element X.</summary>
        public float X { get; }
        /// <summary>Element Y.</summary>
        public float Y { get; }
        /// <summary>Element rotation.</summary>
        public int Rotation { get; }
        /// <summary>Whether it is flipped.</summary>
        public bool Flip { get; }
        /// <summary>Element opacity, as a percentage.</summary>
        public int OpacityPercent { get; }
        /// <summary>Element pattern number; defaults to 0.</summary>
        public uint PatternId { get; }
    }

    /// <summary>Marker: a rectangle whose purpose is decided by its key.</summary>
    public sealed class MapLabelPointDraft
    {
        /// <summary>Creates a marker; rectangle coordinates are in tiles.</summary>
        public MapLabelPointDraft(string key, float x, float y, float width, float height)
        {
            Key = key; X = x; Y = y; Width = width; Height = height;
        }

        /// <summary>Marker key; non-empty, at most 255 bytes (UTF-8).</summary>
        public string Key { get; }
        /// <summary>X of the marker rectangle's top-left corner.</summary>
        public float X { get; }
        /// <summary>Y of the marker rectangle's top-left corner.</summary>
        public float Y { get; }
        /// <summary>Width of the marker rectangle.</summary>
        public float Width { get; }
        /// <summary>Height of the marker rectangle.</summary>
        public float Height { get; }
        /// <summary>X of the marker's focus.</summary>
        public float FocusX { get; set; }
        /// <summary>Y of the marker's focus.</summary>
        public float FocusY { get; set; }
        /// <summary>Marker command.</summary>
        public string Command { get; set; } = "";
        /// <summary>Marker comment.</summary>
        public string Comment { get; set; } = "";
    }

    /// <summary>Gradation direction, matching the Direction byte in vanilla TMAP.</summary>
    public enum MapGradationDirection : byte
    {
        /// <summary>Left: start color on the right, end color on the left (vanilla <c>L</c>).</summary>
        Left = 0,
        /// <summary>Up: start color at the bottom, end color at the top (vanilla <c>T</c>).</summary>
        Top = 1,
        /// <summary>Right: start color on the left, end color on the right (vanilla <c>R</c>).</summary>
        Right = 2,
        /// <summary>Down: start color at the top, end color at the bottom (vanilla <c>B</c>).</summary>
        Bottom = 3,
        /// <summary>Up-left: start color in the bottom-right corner, end color in the top-left, the other two corners halfway between (vanilla <c>LT</c>).</summary>
        LeftTop = 4,
        /// <summary>Up-right: start color in the bottom-left corner, end color in the top-right, the other two corners halfway between (vanilla <c>TR</c>).</summary>
        TopRight = 5,
        /// <summary>Down-left: start color in the top-right corner, end color in the bottom-left, the other two corners halfway between (vanilla <c>BL</c>).</summary>
        BottomLeft = 6,
        /// <summary>Down-right: start color in the top-left corner, end color in the bottom-right, the other two corners halfway between (vanilla <c>RB</c>).</summary>
        RightBottom = 7,
        /// <summary>Circle: the ellipse inscribed in the rectangle, start color at the center and end color at the edge (vanilla <c>CIRCLE</c>).</summary>
        Circle = 8,
        /// <summary>Top-left corner only: only the top-left corner has the start color; it reaches the end color at the top-right to bottom-left diagonal, and the other half is all end color (vanilla <c>SLT</c>).</summary>
        SliceLeftTop = 9,
        /// <summary>Top-right corner only: only the top-right corner has the start color; it reaches the end color at the top-left to bottom-right diagonal, and the other half is all end color (vanilla <c>STR</c>).</summary>
        SliceTopRight = 10,
        /// <summary>Bottom-left corner only: only the bottom-left corner has the start color; it reaches the end color at the top-left to bottom-right diagonal, and the other half is all end color (vanilla <c>SBL</c>).</summary>
        SliceBottomLeft = 11,
        /// <summary>Bottom-right corner only: only the bottom-right corner has the start color; it reaches the end color at the top-right to bottom-left diagonal, and the other half is all end color (vanilla <c>SRB</c>).</summary>
        SliceRightBottom = 12,
        /// <summary>Custom grid gradation: each of the <see cref="MapGradationDraft.SlicerColumns"/> × <see cref="MapGradationDraft.SlicerRows"/> grid points takes a color between the start and end colors (vanilla <c>SLICER</c>).</summary>
        Slicer = 13,
    }

    /// <summary>
    /// Which layer a gradation is drawn on, matching the Order byte in vanilla TMAP.
    /// </summary>
    public enum MapGradationOrder : byte
    {
        /// <summary>Drawn with the chips, in the chips' B layer grid (vanilla <c>CHIP_B</c>).</summary>
        ChipBottom = 0,
        /// <summary>Drawn with the chips, in the chips' G layer grid (vanilla <c>CHIP_G</c>).</summary>
        ChipGround = 1,
        /// <summary>Drawn with the chips, in the chips' T layer grid (vanilla <c>CHIP_T</c>).</summary>
        ChipTop = 2,
        /// <summary>Sky layer, the farthest: right in front of the map background color and behind all chips (vanilla <c>SKY</c>, depth 518.5; background 520).</summary>
        Sky = 3,
        /// <summary>Back layer: right in front of the chips' B layer (vanilla <c>BACK</c>, depth 498.5; B layer 500).</summary>
        Back = 4,
        /// <summary>Ground layer: right in front of the chips' G layer (vanilla <c>GROUND</c>, depth 383.5; G layer 385).</summary>
        Ground = 5,
        /// <summary>
        /// Front layer: right in front of the chips' T layer (vanilla <c>TOP</c>, depth 408.5; T layer 410);
        /// in dungeons that draw the TT layer in front of characters (<c>draw_TT_over_mv</c>, e.g. the tree hollow) it moves to 116.5, in front of the TT layer (130).
        /// </summary>
        Top = 6,
    }

    /// <summary>Gradation: a color gradient inside a rectangle, mapped to the <c>gradation</c> element in .cmap and written as a TMAP <c>GRD</c> entry.</summary>
    public sealed class MapGradationDraft
    {
        readonly List<float> internalX = new();
        readonly List<float> internalY = new();
        readonly List<float> levels = new();

        /// <summary>Creates a gradation; rectangle coordinates are in tiles.</summary>
        public MapGradationDraft(string key, float x, float y, float width, float height)
        {
            Key = key; X = x; Y = y; Width = width; Height = height;
        }

        /// <summary>Gradation key; non-empty, at most 255 bytes (UTF-8).</summary>
        public string Key { get; }
        /// <summary>X of the gradation rectangle's top-left corner.</summary>
        public float X { get; }
        /// <summary>Y of the gradation rectangle's top-left corner.</summary>
        public float Y { get; }
        /// <summary>Width of the gradation rectangle.</summary>
        public float Width { get; }
        /// <summary>Height of the gradation rectangle.</summary>
        public float Height { get; }
        /// <summary>Gradation draw order.</summary>
        public MapGradationOrder Order { get; set; } = MapGradationOrder.Ground;
        /// <summary>Gradation direction.</summary>
        public MapGradationDirection Direction { get; set; } = MapGradationDirection.Left;
        /// <summary>Gradation start color (RGBA).</summary>
        public MapColor StartColor { get; set; } = new(255, 255, 255, 255);
        /// <summary>Gradation end color (RGBA).</summary>
        public MapColor EndColor { get; set; } = new(255, 255, 255, 0);
        /// <summary>Number of slice columns.</summary>
        public byte SlicerColumns { get; set; }
        /// <summary>Number of slice rows.</summary>
        public byte SlicerRows { get; set; }
        /// <summary>Inner X boundaries of the slices.</summary>
        public IList<float> InternalX => internalX;
        /// <summary>Inner Y boundaries of the slices.</summary>
        public IList<float> InternalY => internalY;
        /// <summary>Values of each slice cell.</summary>
        public IList<float> Levels => levels;
    }

    /// <summary>Which layer a sub-map is drawn on, matching the Order byte in vanilla TMAP.</summary>
    public enum MapSubMapOrder : byte
    {
        /// <summary>Sky layer, the farthest (vanilla <c>SKY</c>).</summary>
        Sky = 0,
        /// <summary>Back layer, in front of the sky layer (vanilla <c>BACK</c>).</summary>
        Back = 1,
        /// <summary>Ground layer, in front of the back layer (vanilla <c>GROUND</c>).</summary>
        Ground = 2,
        /// <summary>Front layer, the nearest (vanilla <c>TOP</c>).</summary>
        Top = 3
    }

    /// <summary>Sub-map: embeds another map in the current layer.</summary>
    public sealed class MapSubMapDraft
    {
        /// <summary>Creates a sub-map.</summary>
        public MapSubMapDraft(string targetMapKey) => TargetMapKey = targetMapKey;

        /// <summary>Target map key of the sub-map.</summary>
        public string TargetMapKey { get; }
        /// <summary>Sub-map X position.</summary>
        public float X { get; set; }
        /// <summary>Sub-map Y position.</summary>
        public float Y { get; set; }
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
        /// <summary>Layer the sub-map is drawn on.</summary>
        public MapSubMapOrder Order { get; set; } = MapSubMapOrder.Ground;
        /// <summary>How many copies of the sub-map are tiled horizontally, mapped to the <c>repeatX</c> attribute in .cmap.</summary>
        public byte RepeatX { get; set; }
        /// <summary>How many copies of the sub-map are tiled vertically, mapped to the <c>repeatY</c> attribute in .cmap.</summary>
        public byte RepeatY { get; set; }
        /// <summary>Spacing between horizontally adjacent copies, mapped to the <c>intervalX</c> attribute in .cmap.</summary>
        public float IntervalX { get; set; }
        /// <summary>Spacing between vertically adjacent copies, mapped to the <c>intervalY</c> attribute in .cmap.</summary>
        public float IntervalY { get; set; }
        /// <summary>Sub-map camera length.</summary>
        public float CameraLength { get; set; }
    }

    /// <summary>Joint: a line through several points (see the properties for thickness and color); points can be bound to chips or pictures.</summary>
    public sealed class MapJointDraft
    {
        readonly List<MapJointPointDraft> points = new();

        /// <summary>Creates a joint with no points.</summary>
        public MapJointDraft(float centerX, float centerY)
        {
            CenterX = centerX; CenterY = centerY;
        }

        /// <summary>X of the joint center.</summary>
        public float CenterX { get; set; }
        /// <summary>Y of the joint center.</summary>
        public float CenterY { get; set; }
        /// <summary>Joint line color (RGBA).</summary>
        public MapColor Color { get; set; } = new(255, 255, 255, 255);
        /// <summary>Joint line thickness.</summary>
        public byte Thickness { get; set; } = 1;
        /// <summary>Points on the joint; at most 255 per joint.</summary>
        public IList<MapJointPointDraft> Points => points;

        /// <summary>Adds a point at the end and returns this joint, for chaining.</summary>
        public MapJointDraft AddPoint(float x, float y, string chipId = null)
        {
            points.Add(new MapJointPointDraft(x, y, chipId));
            return this;
        }
    }

    /// <summary>A point on a joint; see <see cref="MapJointDraft"/>.</summary>
    public sealed class MapJointPointDraft
    {
        /// <summary>Creates a joint point.</summary>
        public MapJointPointDraft(float x, float y, string chipId = null)
        {
            X = x; Y = y; ChipId = chipId ?? "";
        }

        /// <summary>X of the joint point.</summary>
        public float X { get; }
        /// <summary>Y of the joint point.</summary>
        public float Y { get; }
        /// <summary><see cref="MapElementDraft.Id"/> of the bound chip or picture; an empty string means not bound.</summary>
        public string ChipId { get; }
    }
}
