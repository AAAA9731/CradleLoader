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

    /// <summary>不依赖游戏世界的核心功能：错误归因、设置项、值类型、Drawing。</summary>
    internal static class CoreTests
    {
        internal const string ExpectedErrorTag = "[CLTest 预期错误]";

        internal static bool HasError(string context, string culprit)
            => ErrorLog.Entries.Any(e => e.Context == context && e.Culprit == culprit);

        [Test(Stage.Startup, "错误上报：Guard 吞掉异常并归到模组包", Order = 20)]
        static void ErrorAttribution()
        {
            string context = ExpectedErrorTag + " Guard 归因";
            bool ok = CLAPI.Errors.Guard(() => throw new InvalidOperationException("expected by CLTest"), context);
            Check.True(!ok, "Guard returns false when the action throws");
            Check.True(HasError(context, "CradleLoader 自动测试"), "the error is attributed to the package (culprits: "
                + string.Join(", ", ErrorLog.Entries.Where(e => e.Context == context).Select(e => e.Culprit ?? "null")) + ")");

            string context2 = ExpectedErrorTag + " Guard<T> 归因";
            int value = CLAPI.Errors.Guard<int>(() => throw new InvalidOperationException("expected by CLTest"), 42, context2);
            Check.Equal(42, value, "Guard<T> returns the fallback");
            Check.True(HasError(context2, "CradleLoader 自动测试"), "Guard<T> error is attributed to the package");
        }

        static SettingGroup Group()
            => Check.NotNull(CLAPI.Settings.Groups.FirstOrDefault(g => g.ModId == "cltest"), "settings group 'cltest' (package assemblies should be scanned)");

        static ValueSettingDefinition<int> IntSetting()
            => Check.NotNull(Group().Settings.OfType<ValueSettingDefinition<int>>().FirstOrDefault(s => s.Id == nameof(TestSettings.IntValue)), "IntValue setting");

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
            ValueSettingDefinition<int> setting = IntSetting();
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
            ValueSettingDefinition<int> setting = IntSetting();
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

        [Test(Stage.Startup, "GameVector2 相等比较", Order = 40)]
        static void Vector()
        {
            var a = new GameVector2(1f, 2f);
            var b = new GameVector2(1f, 2f);
            var c = new GameVector2(2f, 1f);
            Check.True(a == b && !(a != b), "== / !=");
            Check.True(a.Equals(b) && a.Equals((object)b), "Equals");
            Check.True(a != c && !a.Equals(c), "different values");
            Check.Equal(a.GetHashCode(), b.GetHashCode(), "GetHashCode");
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

        [Test(Stage.Startup, "Drawing：顶点统计、透明度、释放", Order = 50)]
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
            try
            {
                DrawNode node = surface.Add(ctx => ctx.FillRect(new DrawRect(-40f, -40f, 80f, 80f), DrawPaint.FromArgb(0x80FF4040u)));
                yield return Wait.Frames(3);
                DrawingDebugStats shown = DrawingAPI.DebugStats;
                Check.Equal(before.SurfaceCount + 1, shown.SurfaceCount, "surface count after create");
                Check.Equal(before.NodeCount + 1, shown.NodeCount, "node count after Add");
                Check.True(shown.VertexCount > before.VertexCount, $"vertex count grows ({before.VertexCount} -> {shown.VertexCount})");

                node.Opacity = 0.5f;
                yield return Wait.Frames(3);
                Check.True(DrawingAPI.DebugStats.VertexCount > before.VertexCount, "vertices still there after changing opacity");

                node.Visible = false;
                yield return Wait.Frames(2);
                node.Visible = true;
                yield return Wait.Frames(2);
                Check.True(DrawingAPI.DebugStats.VertexCount > before.VertexCount, "vertices still there after hide/show");
            }
            finally
            {
                surface.Dispose();
            }

            yield return Wait.Frames(3);
            DrawingDebugStats after = DrawingAPI.DebugStats;
            Check.Equal(before.SurfaceCount, after.SurfaceCount, "surface count after Dispose");
            Check.Equal(before.NodeCount, after.NodeCount, "node count after Dispose");
            Check.Equal(before.VertexCount, after.VertexCount, "vertex count after Dispose");
        }
    }
}
