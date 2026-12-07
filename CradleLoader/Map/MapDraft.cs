using System.Collections.Generic;

namespace CradleLoader.Map
{
    /// <summary>尚未写盘的完整 TMAP v4 地图，宽高以地图格计。</summary>
    public sealed class MapDraft
    {
        readonly List<MapLayerDraft> layers = new();
        readonly List<string> cspKeys = new();
        readonly List<string> editorAdditional = new();
        readonly List<MapMeshRectDraft> meshRects = new();

        /// <summary>创建一张没有图层的地图草稿。</summary>
        public MapDraft(string key, int width, int height)
        {
            Key = key;
            Width = width;
            Height = height;
        }

        /// <summary>地图 key，也是写出的 <c>key.tmap</c> 的文件名。</summary>
        public string Key { get; }
        /// <summary>地图的宽度。</summary>
        public int Width { get; }
        /// <summary>地图的高度。</summary>
        public int Height { get; }
        /// <summary>背景色。</summary>
        public MapColor Background { get; set; } = MapColor.DefaultBackground;
        /// <summary>地图注释，游戏把它当作这张图的 Meta。</summary>
        public string Comment { get; set; } = "";
        /// <summary>TMAP 头部 CSP 标记的期望数量（0 到 255）。</summary>
        public byte CspExpectedCount { get; set; }
        /// <summary>TMAP 头部 CSP 标记里的 key 列表，最多 255 个，每个非空、最多 255 字节（UTF-8）。</summary>
        public IList<string> CspKeys => cspKeys;
        /// <summary>TMAP 头部的编辑器附加字符串，最多 255 个，每个非空、最多 255 字节（UTF-8）。</summary>
        public IList<string> EditorAdditional => editorAdditional;
        /// <summary>TMAP 头部的网格矩形列表，最多 255 个。</summary>
        public IList<MapMeshRectDraft> MeshRects => meshRects;
        /// <summary>图层列表，从底层到顶层。</summary>
        public IReadOnlyList<MapLayerDraft> Layers => layers;

        /// <summary>在最上面添加一个图层，并返回它。</summary>
        public MapLayerDraft AddLayer(string name, bool isKeyLayer = false)
        {
            var layer = new MapLayerDraft(name) { IsKeyLayer = isKeyLayer };
            layers.Add(layer);
            return layer;
        }

        /// <summary>在 TMAP 头部添加一个网格矩形，返回本草稿，便于链式调用。</summary>
        public MapDraft AddMeshRect(byte index, float x, float y, float width, float height)
        {
            meshRects.Add(new MapMeshRectDraft(index, x, y, width, height));
            return this;
        }
    }

    /// <summary>TMAP 头部的网格矩形，见 <see cref="MapDraft.AddMeshRect"/>。</summary>
    public sealed class MapMeshRectDraft
    {
        /// <summary>创建一个网格矩形，参数含义见 <see cref="MapDraft.AddMeshRect"/>。</summary>
        public MapMeshRectDraft(byte index, float x, float y, float width, float height)
        {
            Index = index; X = x; Y = y; Width = width; Height = height;
        }

        /// <summary>网格矩形的编号。</summary>
        public byte Index { get; }
        /// <summary>网格矩形的 X 坐标。</summary>
        public float X { get; }
        /// <summary>网格矩形的 Y 坐标。</summary>
        public float Y { get; }
        /// <summary>网格矩形的宽。</summary>
        public float Width { get; }
        /// <summary>网格矩形的高。</summary>
        public float Height { get; }
    }

    /// <summary>新地图中的一个图层；列表顺序为底层到顶层。</summary>
    public sealed class MapLayerDraft
    {
        readonly List<MapElementDraft> elements = new();
        readonly List<MapLabelPointDraft> labelPoints = new();
        readonly List<MapGradationDraft> gradations = new();
        readonly List<MapSubMapDraft> subMaps = new();
        readonly List<MapJointDraft> joints = new();

        internal MapLayerDraft(string name) => Name = name;

        /// <summary>图层的名字。</summary>
        public string Name { get; }
        /// <summary>图层的注释。</summary>
        public string Comment { get; set; } = "";
        /// <summary>是否为主层。</summary>
        public bool IsKeyLayer { get; set; }
        /// <summary>图层颜色（ARGB 写入 TMAP）。</summary>
        public MapColor Color { get; set; } = MapColor.DefaultLayer;
        /// <summary>图块和装饰图列表，按添加顺序写入 TMAP。</summary>
        public IReadOnlyList<MapElementDraft> Elements => elements;
        /// <summary>标记点列表。</summary>
        public IReadOnlyList<MapLabelPointDraft> LabelPoints => labelPoints;
        /// <summary>渐变列表。</summary>
        public IReadOnlyList<MapGradationDraft> Gradations => gradations;
        /// <summary>子地图列表。</summary>
        public IReadOnlyList<MapSubMapDraft> SubMaps => subMaps;
        /// <summary>关节列表。</summary>
        public IReadOnlyList<MapJointDraft> Joints => joints;

        /// <summary>添加一个图块，返回本层，便于链式调用。</summary>
        public MapLayerDraft AddChip(string imageSource, float x, float y, int quarterTurns = 0,
            bool flip = false, int opacityPercent = 100, uint patternId = 0, string id = null)
        {
            AddChipElement(imageSource, x, y, quarterTurns, flip, opacityPercent, patternId, id);
            return this;
        }

        /// <summary>添加一个图块并返回它。</summary>
        public MapElementDraft AddChipElement(string imageSource, float x, float y, int quarterTurns = 0,
            bool flip = false, int opacityPercent = 100, uint patternId = 0, string id = null)
        {
            var value = new MapElementDraft(MapElementKind.Chip, imageSource, x, y,
                quarterTurns, flip, opacityPercent, patternId, id);
            elements.Add(value);
            return value;
        }

        /// <summary>添加一张装饰图，返回本层，便于链式调用。</summary>
        public MapLayerDraft AddPicture(string imageSource, float x, float y, int rotationDegrees = 0,
            bool flip = false, int opacityPercent = 100, uint patternId = 0, string id = null)
        {
            AddPictureElement(imageSource, x, y, rotationDegrees, flip, opacityPercent, patternId, id);
            return this;
        }

        /// <summary>添加一张装饰图并返回它。</summary>
        public MapElementDraft AddPictureElement(string imageSource, float x, float y, int rotationDegrees = 0,
            bool flip = false, int opacityPercent = 100, uint patternId = 0, string id = null)
        {
            var value = new MapElementDraft(MapElementKind.Picture, imageSource, x, y,
                rotationDegrees, flip, opacityPercent, patternId, id);
            elements.Add(value);
            return value;
        }

        /// <summary>添加一个标记点，返回本层，便于链式调用。</summary>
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

        /// <summary>添加一个渐变，返回本层，便于链式调用。</summary>
        public MapLayerDraft AddGradation(MapGradationDraft gradation)
        {
            gradations.Add(gradation);
            return this;
        }

        /// <summary>添加一个子地图，返回本层，便于链式调用。</summary>
        public MapLayerDraft AddSubMap(MapSubMapDraft subMap)
        {
            subMaps.Add(subMap);
            return this;
        }

        /// <summary>添加一条关节，返回本层，便于链式调用。</summary>
        public MapLayerDraft AddJoint(MapJointDraft joint)
        {
            joints.Add(joint);
            return this;
        }
    }

    /// <summary>图层元素的种类，图块或装饰图。</summary>
    public enum MapElementKind
    {
        /// <summary>图块，写入 TMAP 的 <c>CP</c> 项。</summary>
        Chip,
        /// <summary>装饰图，写入 TMAP 的 <c>PIC</c> 项。</summary>
        Picture
    }

    /// <summary>图层中的一个图块或装饰图，由 <see cref="MapLayerDraft.AddChip"/> 等方法添加。</summary>
    public sealed class MapElementDraft
    {
        internal MapElementDraft(MapElementKind kind, string imageSource, float x, float y,
            int rotation, bool flip, int opacityPercent, uint patternId, string id)
        {
            Kind = kind; ImageSource = imageSource; X = x; Y = y; Rotation = rotation;
            Flip = flip; OpacityPercent = opacityPercent; PatternId = patternId; Id = id ?? "";
        }

        /// <summary>元素的种类，即图块或装饰图。</summary>
        public MapElementKind Kind { get; }
        /// <summary>元素编号，同一张地图里唯一；空串表示没有编号。</summary>
        public string Id { get; }
        /// <summary>元素的图像来源。</summary>
        public string ImageSource { get; }
        /// <summary>元素的 X 坐标。</summary>
        public float X { get; }
        /// <summary>元素的 Y 坐标。</summary>
        public float Y { get; }
        /// <summary>元素的旋转量。</summary>
        public int Rotation { get; }
        /// <summary>是否翻转。</summary>
        public bool Flip { get; }
        /// <summary>元素的不透明度，百分比。</summary>
        public int OpacityPercent { get; }
        /// <summary>元素的图案编号，缺省 0。</summary>
        public uint PatternId { get; }
    }

    /// <summary>标记点：一个矩形，用途由 key 决定。</summary>
    public sealed class MapLabelPointDraft
    {
        /// <summary>创建一个标记点，矩形坐标单位为格。</summary>
        public MapLabelPointDraft(string key, float x, float y, float width, float height)
        {
            Key = key; X = x; Y = y; Width = width; Height = height;
        }

        /// <summary>标记点的 key，非空，最多 255 字节（UTF-8）。</summary>
        public string Key { get; }
        /// <summary>标记点矩形左上角的 X 坐标。</summary>
        public float X { get; }
        /// <summary>标记点矩形左上角的 Y 坐标。</summary>
        public float Y { get; }
        /// <summary>标记点矩形的宽。</summary>
        public float Width { get; }
        /// <summary>标记点矩形的高。</summary>
        public float Height { get; }
        /// <summary>标记点焦点的 X 坐标。</summary>
        public float FocusX { get; set; }
        /// <summary>标记点焦点的 Y 坐标。</summary>
        public float FocusY { get; set; }
        /// <summary>标记点的命令。</summary>
        public string Command { get; set; } = "";
        /// <summary>标记点的注释。</summary>
        public string Comment { get; set; } = "";
    }

    /// <summary>渐变方向，对应原版 TMAP 的 Direction 字节。</summary>
    public enum MapGradationDirection : byte
    {
        /// <summary>向左：右边是起始色，左边是结束色（原版 <c>L</c>）。</summary>
        Left = 0,
        /// <summary>向上：下边是起始色，上边是结束色（原版 <c>T</c>）。</summary>
        Top = 1,
        /// <summary>向右：左边是起始色，右边是结束色（原版 <c>R</c>）。</summary>
        Right = 2,
        /// <summary>向下：上边是起始色，下边是结束色（原版 <c>B</c>）。</summary>
        Bottom = 3,
        /// <summary>向左上：右下角是起始色，左上角是结束色，另两个角取两色各半（原版 <c>LT</c>）。</summary>
        LeftTop = 4,
        /// <summary>向右上：左下角是起始色，右上角是结束色，另两个角取两色各半（原版 <c>TR</c>）。</summary>
        TopRight = 5,
        /// <summary>向左下：右上角是起始色，左下角是结束色，另两个角取两色各半（原版 <c>BL</c>）。</summary>
        BottomLeft = 6,
        /// <summary>向右下：左上角是起始色，右下角是结束色，另两个角取两色各半（原版 <c>RB</c>）。</summary>
        RightBottom = 7,
        /// <summary>圆形：矩形内切的椭圆，中心是起始色，边缘是结束色（原版 <c>CIRCLE</c>）。</summary>
        Circle = 8,
        /// <summary>左上单角：只有左上角是起始色，到右上—左下对角线时已变成结束色，另一半全是结束色（原版 <c>SLT</c>）。</summary>
        SliceLeftTop = 9,
        /// <summary>右上单角：只有右上角是起始色，到左上—右下对角线时已变成结束色，另一半全是结束色（原版 <c>STR</c>）。</summary>
        SliceTopRight = 10,
        /// <summary>左下单角：只有左下角是起始色，到左上—右下对角线时已变成结束色，另一半全是结束色（原版 <c>SBL</c>）。</summary>
        SliceBottomLeft = 11,
        /// <summary>右下单角：只有右下角是起始色，到右上—左下对角线时已变成结束色，另一半全是结束色（原版 <c>SRB</c>）。</summary>
        SliceRightBottom = 12,
        /// <summary>自定义网格渐变：<see cref="MapGradationDraft.SlicerColumns"/> × <see cref="MapGradationDraft.SlicerRows"/> 个网格点逐点在起始色和结束色之间取色（原版 <c>SLICER</c>）。</summary>
        Slicer = 13,
    }

    /// <summary>
    /// 渐变画在哪一层，对应原版 TMAP 的 Order 字节。
    /// </summary>
    public enum MapGradationOrder : byte
    {
        /// <summary>和图块一起画，进图块的 B 层网格（原版 <c>CHIP_B</c>）。</summary>
        ChipBottom = 0,
        /// <summary>和图块一起画，进图块的 G 层网格（原版 <c>CHIP_G</c>）。</summary>
        ChipGround = 1,
        /// <summary>和图块一起画，进图块的 T 层网格（原版 <c>CHIP_T</c>）。</summary>
        ChipTop = 2,
        /// <summary>天空层，最远：紧贴在地图底色前面、所有图块后面（原版 <c>SKY</c>，深度 518.5，底色 520）。</summary>
        Sky = 3,
        /// <summary>背景层：紧贴在图块 B 层前面（原版 <c>BACK</c>，深度 498.5，B 层 500）。</summary>
        Back = 4,
        /// <summary>地面层：紧贴在图块 G 层前面（原版 <c>GROUND</c>，深度 383.5，G 层 385）。</summary>
        Ground = 5,
        /// <summary>
        /// 前景层：紧贴在图块 T 层前面（原版 <c>TOP</c>，深度 408.5，T 层 410）；
        /// 在把 TT 层画到角色前面的地牢（<c>draw_TT_over_mv</c>，如树洞）里提到 116.5，在 TT 层（130）前面。
        /// </summary>
        Top = 6,
    }

    /// <summary>渐变：矩形内的颜色渐变，对应 .cmap 的 <c>gradation</c> 元素，写入 TMAP 的 <c>GRD</c> 项。</summary>
    public sealed class MapGradationDraft
    {
        readonly List<float> internalX = new();
        readonly List<float> internalY = new();
        readonly List<float> levels = new();

        /// <summary>创建一个渐变，矩形坐标单位为格。</summary>
        public MapGradationDraft(string key, float x, float y, float width, float height)
        {
            Key = key; X = x; Y = y; Width = width; Height = height;
        }

        /// <summary>渐变的 key，非空，最多 255 字节（UTF-8）。</summary>
        public string Key { get; }
        /// <summary>渐变矩形左上角的 X 坐标。</summary>
        public float X { get; }
        /// <summary>渐变矩形左上角的 Y 坐标。</summary>
        public float Y { get; }
        /// <summary>渐变矩形的宽。</summary>
        public float Width { get; }
        /// <summary>渐变矩形的高。</summary>
        public float Height { get; }
        /// <summary>渐变的绘制顺序。</summary>
        public MapGradationOrder Order { get; set; } = MapGradationOrder.Ground;
        /// <summary>渐变的方向。</summary>
        public MapGradationDirection Direction { get; set; } = MapGradationDirection.Left;
        /// <summary>渐变的起始颜色（RGBA）。</summary>
        public MapColor StartColor { get; set; } = new(255, 255, 255, 255);
        /// <summary>渐变的结束颜色（RGBA）。</summary>
        public MapColor EndColor { get; set; } = new(255, 255, 255, 0);
        /// <summary>切片列数。</summary>
        public byte SlicerColumns { get; set; }
        /// <summary>切片行数。</summary>
        public byte SlicerRows { get; set; }
        /// <summary>切片的内部 X 分界。</summary>
        public IList<float> InternalX => internalX;
        /// <summary>切片的内部 Y 分界。</summary>
        public IList<float> InternalY => internalY;
        /// <summary>切片各格的取值。</summary>
        public IList<float> Levels => levels;
    }

    /// <summary>子地图画在哪一层，对应原版 TMAP 的 Order 字节。</summary>
    public enum MapSubMapOrder : byte
    {
        /// <summary>天空层，最远（原版 <c>SKY</c>）。</summary>
        Sky = 0,
        /// <summary>背景层，在天空层前面（原版 <c>BACK</c>）。</summary>
        Back = 1,
        /// <summary>地面层，在背景层前面（原版 <c>GROUND</c>）。</summary>
        Ground = 2,
        /// <summary>前景层，最近（原版 <c>TOP</c>）。</summary>
        Top = 3
    }

    /// <summary>子地图：把另一张地图嵌在当前层里。</summary>
    public sealed class MapSubMapDraft
    {
        /// <summary>创建一个子地图。</summary>
        public MapSubMapDraft(string targetMapKey) => TargetMapKey = targetMapKey;

        /// <summary>子地图的目标地图 key。</summary>
        public string TargetMapKey { get; }
        /// <summary>子地图的 X 位置。</summary>
        public float X { get; set; }
        /// <summary>子地图的 Y 位置。</summary>
        public float Y { get; set; }
        /// <summary>子地图的 X 基准。</summary>
        public float BaseX { get; set; }
        /// <summary>子地图的 Y 基准。</summary>
        public float BaseY { get; set; }
        /// <summary>子地图 X 方向的缩放。</summary>
        public float ScaleX { get; set; } = 1;
        /// <summary>子地图 Y 方向的缩放。</summary>
        public float ScaleY { get; set; } = 1;
        /// <summary>子地图 X 方向的滚动量。</summary>
        public float ScrollX { get; set; }
        /// <summary>子地图 Y 方向的滚动量。</summary>
        public float ScrollY { get; set; }
        /// <summary>子地图的绘制层。</summary>
        public MapSubMapOrder Order { get; set; } = MapSubMapOrder.Ground;
        /// <summary>子地图横向铺几份，对应 .cmap 的 <c>repeatX</c> 属性。</summary>
        public byte RepeatX { get; set; }
        /// <summary>子地图纵向铺几份，对应 .cmap 的 <c>repeatY</c> 属性。</summary>
        public byte RepeatY { get; set; }
        /// <summary>横向相邻两份的间距，对应 .cmap 的 <c>intervalX</c> 属性。</summary>
        public float IntervalX { get; set; }
        /// <summary>纵向相邻两份的间距，对应 .cmap 的 <c>intervalY</c> 属性。</summary>
        public float IntervalY { get; set; }
        /// <summary>子地图的相机长度。</summary>
        public float CameraLength { get; set; }
    }

    /// <summary>关节：由若干点连成的一条线（粗细和颜色见属性），点可以绑定到图块或装饰图上。</summary>
    public sealed class MapJointDraft
    {
        readonly List<MapJointPointDraft> points = new();

        /// <summary>创建一条没有点的关节。</summary>
        public MapJointDraft(float centerX, float centerY)
        {
            CenterX = centerX; CenterY = centerY;
        }

        /// <summary>关节中心的 X 坐标。</summary>
        public float CenterX { get; set; }
        /// <summary>关节中心的 Y 坐标。</summary>
        public float CenterY { get; set; }
        /// <summary>关节线的颜色（RGBA）。</summary>
        public MapColor Color { get; set; } = new(255, 255, 255, 255);
        /// <summary>关节线的粗细。</summary>
        public byte Thickness { get; set; } = 1;
        /// <summary>关节上的点，每条关节最多 255 个。</summary>
        public IList<MapJointPointDraft> Points => points;

        /// <summary>在末尾添加一个点，返回本关节，便于链式调用。</summary>
        public MapJointDraft AddPoint(float x, float y, string chipId = null)
        {
            points.Add(new MapJointPointDraft(x, y, chipId));
            return this;
        }
    }

    /// <summary>关节上的一个点，见 <see cref="MapJointDraft"/>。</summary>
    public sealed class MapJointPointDraft
    {
        /// <summary>创建一个关节点。</summary>
        public MapJointPointDraft(float x, float y, string chipId = null)
        {
            X = x; Y = y; ChipId = chipId ?? "";
        }

        /// <summary>关节点的 X 坐标。</summary>
        public float X { get; }
        /// <summary>关节点的 Y 坐标。</summary>
        public float Y { get; }
        /// <summary>绑定的图块或装饰图的 <see cref="MapElementDraft.Id"/>；空串表示不绑定。</summary>
        public string ChipId { get; }
    }
}
