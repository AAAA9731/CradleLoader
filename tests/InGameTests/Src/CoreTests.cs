using System;
using System.Collections;
using System.Linq;
using CradleLoader;
using CradleLoader.API;
using CradleLoader.Drawing;
using CradleLoader.Errors;
using CradleLoader.Settings;

namespace CLTest
{
    [CLSettingGroup("cltest", "CradleLoader 自动测试")]
    public static class TestSettings
    {
        [CLSetting("测试整数", Min = 0, Max = 10, OnChanged = nameof(OnIntChanged))]
        public static int IntValue = 5;

        [CLSetting("测试开关")]
        public static bool Flag = true;

        internal static int ChangedCalls;
        internal static int LastChanged = -1;

        static void OnIntChanged(int value)
        {
            ChangedCalls++;
            LastChanged = value;
        }
    }

    /// <summary>不依赖游戏世界的核心功能：错误上报、设置项、值类型、Drawing。</summary>
    internal static class CoreTests
    {
        internal const string ExpectedErrorTag = "[CLTest 预期错误]";

        internal static bool HasError(string context)
            => ErrorLog.Entries.Any(e => e.Context == context);

        [Test(Stage.Startup, "错误上报：Guard 吞掉异常并记进错误记录", Order = 20)]
        static void ErrorReporting()
        {
            string context = ExpectedErrorTag + " Guard";
            bool ok = CLAPI.Errors.Guard(() => throw new InvalidOperationException("expected by CLTest"), context);
            Check.True(!ok, "Guard returns false when the action throws");
            Check.True(HasError(context), "the error is recorded");

            string context2 = ExpectedErrorTag + " Guard<T>";
            int value = CLAPI.Errors.Guard<int>(() => throw new InvalidOperationException("expected by CLTest"), 42, context2);
            Check.Equal(42, value, "Guard<T> returns the fallback");
            Check.True(HasError(context2), "Guard<T> error is recorded");
        }

        static SettingGroup Group()
            => Check.NotNull(CLAPI.Settings.Groups.FirstOrDefault(g => g.ModId == "cltest"), "settings group 'cltest' (package assemblies should be scanned)");

        static SettingDefinition<int> IntSetting()
            => Check.NotNull(Group().Settings.OfType<SettingDefinition<int>>().FirstOrDefault(s => s.Id == nameof(TestSettings.IntValue)), "IntValue setting");

        [Test(Stage.Startup, "设置项：包里的设置类被扫描登记", Order = 30)]
        static void SettingsRegistered()
        {
            SettingGroup group = Group();
            Check.Equal("CradleLoader 自动测试", group.DisplayName, "group display name");
            Check.Equal(2, group.Settings.Count, "setting count");
        }

        [Test(Stage.Startup, "设置项：越界值夹回范围、OnChanged 回调", Order = 31)]
        static void SettingsCoerce()
        {
            SettingDefinition<int> setting = IntSetting();
            int original = TestSettings.IntValue;
            try
            {
                int calls = TestSettings.ChangedCalls;
                setting.BoxedValue = 999;
                Check.Equal(10, TestSettings.IntValue, "value above Max is clamped into the field");
                setting.BoxedValue = -5;
                Check.Equal(0, TestSettings.IntValue, "value below Min is clamped into the field");
                Check.Equal(calls + 2, TestSettings.ChangedCalls, "OnChanged calls");
                Check.Equal(0, TestSettings.LastChanged, "OnChanged receives the clamped value");
            }
            finally
            {
                TestSettings.IntValue = original;
            }
        }

        [Test(Stage.Startup, "设置项：字段是唯一真值源", Order = 32)]
        static void SettingsFieldIsTruth()
        {
            SettingDefinition<int> setting = IntSetting();
            int original = TestSettings.IntValue;
            try
            {
                TestSettings.IntValue = 7;
                Check.Equal(7, setting.Value, "setting reads the field written directly");
                TestSettings.IntValue = 50;
                Check.Equal(10, setting.Value, "out-of-range field value is clamped when read");
                Check.Equal(50, TestSettings.IntValue, "reading does not write back to the field");
            }
            finally
            {
                TestSettings.IntValue = original;
            }
        }

        [Test(Stage.Startup, "本地化：&&key 求值、单个 & 原样、原版 key 优先、加载器文案进原版查表", Order = 35)]
        static IEnumerator LocalizationConvention()
        {
            // 原版文本表在标题画面异步载入，OnDataLoaded 时可能还没好。
            yield return Wait.Until(() => XX.TX.Get("Submit") != "", 1200, "vanilla text tables loaded");

            Check.Equal("A & B", CLAPI.Localization.Text("A & B"), "a single & is literal text");
            Check.Equal("&cl_name", CLAPI.Localization.Text("&cl_name"), "&key is literal text, not a key");
            Check.Equal(null, CLAPI.Localization.Text(null), "null stays null");

            // 原版有的 key 用原版文案。
            Check.Equal(XX.TX.Get("Submit"), CLAPI.Localization.Text("&&Submit"), "vanilla key Submit");

            // CradleLoader 内置文案：自己求值与原版 TX.Get 查到同一份。
            string name = CLAPI.Localization.Text("&&cl_name");
            Check.True(name == "CradleLoader" || name == "摇篮模组" || name == "搖籃模組", $"cl_name resolves (got \"{name}\")");
            Check.Equal(name, XX.TX.Get("cl_name"), "TX.Get sees CradleLoader's text table");

            // 哪儿都查不到时显示 key 本身。
            Check.Equal("cltest_no_such_key", CLAPI.Localization.Text("&&cltest_no_such_key"), "missing key shows the key");
        }

        [Test(Stage.Startup, "资源就绪：WhenReady 在就绪后执行", Order = 40)]
        static IEnumerator AssetsReady()
        {
            bool ran = false;
            bool readyWhenRan = false;
            CLAPI.Game.Assets.WhenReady(() =>
            {
                ran = true;
                readyWhenRan = CLAPI.Game.Assets.IsReady;
            });
            Check.Throws<ArgumentNullException>(() => CLAPI.Game.Assets.WhenReady(null), "WhenReady(null)");

            yield return Wait.Until(() => ran, 1700, "WhenReady callback");
            Check.True(readyWhenRan, "IsReady is true inside the callback");
        }

        static bool DrawingReady()
        {
            try
            {
                DrawingAPI.MeasureText("A", new TextStyle());
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        [Test(Stage.Startup, "Drawing：路径+文本、顶点统计、透明度、构建回调里加节点、释放", Order = 50)]
        static IEnumerator Drawing()
        {
            yield return Wait.Until(DrawingReady, 1200, "game assets ready for Drawing");
            DrawingDebugStats before = DrawingAPI.DebugStats;
            DrawingSurface surface = DrawingAPI.CreateSurface(new DrawingSurfaceOptions
            {
                Space = DrawSpace.Screen,
                Plane = DrawPlane.Hud,
                DebugName = "CLTest",
            });
            DrawNode node = null;
            try
            {
                var label = new TextStyle
                {
                    FontSize = 18f,
                    HorizontalAlign = TextHorizontalAlign.Center,
                    VerticalAlign = TextVerticalAlign.Middle,
                };
                TextMeasurement size = DrawingAPI.MeasureText("CLTest", label);
                Check.True(size.Width > 0f && size.Height > 0f, $"MeasureText gives a positive size ({size})");

                // 矩形就是一条闭合路径：按量出来的文字大小四周各留 8 像素。
                float halfWidth = size.Width * 0.5f + 8f;
                float halfHeight = size.Height * 0.5f + 8f;
                DrawPath box = new DrawPath()
                    .MoveTo(new DrawPoint(-halfWidth, -halfHeight))
                    .LineTo(new DrawPoint(halfWidth, -halfHeight))
                    .LineTo(new DrawPoint(halfWidth, halfHeight))
                    .LineTo(new DrawPoint(-halfWidth, halfHeight))
                    .Close();
                var boxStyle = new DrawPathStyle
                {
                    Fill = DrawPaint.FromArgb(0x80FF4040u),
                    Stroke = new DrawStroke(0xFFFFFFFFu, 2f),
                };
                node = surface.Add(ctx =>
                {
                    ctx.DrawPath(box, boxStyle);
                    ctx.DrawText("CLTest", default, label);
                });
                yield return Wait.Frames(3);
                DrawingDebugStats shown = DrawingAPI.DebugStats;
                Check.Equal(before.SurfaceCount + 1, shown.SurfaceCount, "surface count after create");
                Check.Equal(before.NodeCount + 1, shown.NodeCount, "node count after Add");
                Check.Equal(before.TextCount + 1, shown.TextCount, "text count after Add");
                Check.True(shown.VertexCount > before.VertexCount, $"vertex count grows ({before.VertexCount} -> {shown.VertexCount})");

                node.Opacity = 0.5f;
                yield return Wait.Frames(3);
                Check.True(DrawingAPI.DebugStats.VertexCount > before.VertexCount, "vertices still there after changing opacity");

                node.Visible = false;
                yield return Wait.Frames(2);
                node.Visible = true;
                yield return Wait.Frames(2);
                Check.True(DrawingAPI.DebugStats.VertexCount > before.VertexCount, "vertices still there after hide/show");

                // 构建回调里加节点：Surface.Invalidate 遍历的是快照，不会因为集合被改而抛异常。
                int spawnerBuilds = 0;
                surface.Add(ctx =>
                {
                    if (spawnerBuilds++ > 0)
                    {
                        surface.Add(_ => { });
                    }
                });
                surface.Invalidate();
                Check.Equal(before.NodeCount + 3, DrawingAPI.DebugStats.NodeCount, "node added from a build callback during Invalidate");
            }
            finally
            {
                surface.Dispose();
            }

            // 释放后：除 Dispose/IsDisposed 外一律 ObjectDisposedException，重复 Dispose 安静返回。
            Check.True(surface.IsDisposed, "surface.IsDisposed after Dispose");
            Check.True(node.IsDisposed, "node.IsDisposed after its surface is disposed");
            Check.Throws<ObjectDisposedException>(() => _ = node.Opacity, "node getter after surface Dispose");
            Check.Throws<ObjectDisposedException>(() => node.Visible = false, "node setter after surface Dispose");
            Check.Throws<ObjectDisposedException>(() => node.Invalidate(), "node.Invalidate after surface Dispose");
            Check.Throws<ObjectDisposedException>(() => _ = surface.Position, "surface getter after Dispose");
            Check.Throws<ObjectDisposedException>(() => surface.Add(_ => { }), "surface.Add after Dispose");
            node.Dispose();
            surface.Dispose();

            yield return Wait.Frames(3);
            DrawingDebugStats after = DrawingAPI.DebugStats;
            Check.Equal(before.SurfaceCount, after.SurfaceCount, "surface count after Dispose");
            Check.Equal(before.NodeCount, after.NodeCount, "node count after Dispose");
            Check.Equal(before.VertexCount, after.VertexCount, "vertex count after Dispose");
            Check.Equal(before.TextCount, after.TextCount, "text count after Dispose");
        }
    }
}
