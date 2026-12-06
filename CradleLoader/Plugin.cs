using System;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.Mono;
using HarmonyLib;

namespace CradleLoader
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public class Plugin : BaseUnityPlugin
    {
        internal static new ManualLogSource Logger;

        private Harmony harmony;

        private void Awake()
        {
            Infra.CallbackRuntime.CaptureMainThread();

            Logger = base.Logger;

            // 设置要到 Start 才载入，控制台要等那时才开：先把启动期的警告和错误存下来，控制台第一次开时补进去。
            DevConsole.ConsoleLog.StartBuffering();

            // 游戏版本与构建目标不一致时什么都不启动：各模块、补丁和每帧泵都可能碰到已改变的游戏成员。
            // 提示框由另一个组件（GameVersionNotice）绘制；禁用本组件后 Start、Update、LateUpdate 都不会再被调用。
            string versionProblem = Infra.GameVersionGuard.Check();
            if (versionProblem != null)
            {
                Logger.LogError($"[CradleLoader] {versionProblem}");
                gameObject.AddComponent<Infra.GameVersionNotice>();
                enabled = false;
                return;
            }

            if (Infra.GameVersionGuard.BuiltFor == null || Infra.GameVersionGuard.Running == null)
            {
                Logger.LogWarning($"[CradleLoader] Could not verify the game version (built for {Infra.GameVersionGuard.BuiltFor ?? "?"}, running {Infra.GameVersionGuard.Running ?? "?"}).");
            }

            // 全局错误捕获最先装上：后面任何一步失败都能留下记录。
            Errors.ErrorCapture.Install();

            // 目录建不出来不该把整个 Awake 掀掉，否则 Unity 不会再调 Start，子系统全部起不来。
            CLAPI.Errors.Guard(
                CLAPI.Paths.EnsureDirectories,
                "creating the CradleLoader directory structure");

            // 模组包已由预加载器装进 plugins，BepInEx 会在本插件之后加载它们；这里先读状态文件建包列表，模组的 Awake 里就能查到自己的包。
            CLAPI.Errors.Guard(Loader.Packages.ModPackageLoader.Install, "installing the mod package loader");

            // 内置文案（核心与各模块的全部文案表）在 Awake 一次登记完，早于一切 .clang，之后任何时候查都查得到。
            Localization.BuiltinTexts.RegisterAll();

            harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            PatchAllIndividually();

            Logger.LogMessage(Logo);
        }

        /// <summary>逐个类应用 Harmony 补丁而非一把 <c>PatchAll()</c>：后者全有全无，一个补丁坏了会连累其它子系统全不起来；逐类应用则坏一个报错跳过，其余照常。</summary>
        private void PatchAllIndividually()
        {
            int applied = 0;

            foreach (Type type in CLAPI.Types.Of(typeof(Plugin).Assembly))
            {
                try
                {
                    // 没标 [HarmonyPatch] 的类型，Patch() 是空操作。
                    if (harmony.CreateClassProcessor(type).Patch() != null)
                    {
                        applied++;
                    }
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"applying patch {type.Name}");
                    Logger.LogError($"[CradleLoader] The feature owned by patch {type.Name} is unavailable this session.");
                }
            }

            Logger.LogMessage($"[CradleLoader] Applied {applied} Harmony patches.");
        }

        /// <summary>
        /// 各模块在这里初始化：此时所有插件都已 Awake，扫描模组内容不会漏。顺序就是依赖关系：最先登记 <c>[CLSaveData]</c>，Magic 的图片要用 Res；
        /// 设置项最后扫描，所以各模块 Initialize 期间 <c>[CLSetting]</c> 字段还是默认值，要在值载入后做事用 <see cref="Settings.CLSettingGroupAttribute.OnLoaded"/>。
        /// </summary>
        private void Start()
        {
            CLAPI.Errors.Guard(Save.SaveRuntime.ScanAll, "registering [CLSaveData] classes");
            CLAPI.Errors.Guard(Res.Runtime.ResRuntime.Init, "initializing Res");
            CLAPI.Errors.Guard(Localization.ClangRegistryScanner.ScanAll, "registering .clang texts");
            CLAPI.Errors.Guard(Loader.CLManagementUI.RegisterButton, "adding the mod management button");
            CLAPI.Errors.Guard(UI.UiModule.Initialize, "initializing UI");
            CLAPI.Errors.Guard(Addons.AddonsModule.Initialize, "initializing Addons");
            CLAPI.Errors.Guard(Magic.MagicModule.Initialize, "initializing Magic");
            CLAPI.Errors.Guard(Map.MapModule.Initialize, "initializing Map");
            CLAPI.Errors.Guard(Particles.ParticlesModule.Initialize, "initializing Particles");
            CLAPI.Errors.Guard(AI.AIModule.Initialize, "initializing AI");
            CLAPI.Errors.Guard(Events.EventModule.Initialize, "scanning [CLEventCommand] methods");
            CLAPI.Errors.Guard(Map.Internal.MapRegistry.ScanAll, "scanning [CLCmap] and [CLCmapConnections] classes");
            CLAPI.Errors.Guard(Crafting.CraftingModule.Initialize, "scanning [CLCraftTable] classes");

            CLAPI.Errors.Guard(Settings.SettingsAttributeScanner.ScanAll, "scanning [CLSetting] declarations");

            // 全部内容登记完了，最后通知各模组包的入口类。
            CLAPI.Errors.Guard(Loader.Packages.ModPackageLoader.NotifyDataLoaded, "notifying mod packages that data is loaded");
        }

        /// <summary>CradleLoader 自己的每帧派发点：先把补丁在游戏里当场入队的回调派发出去，再推进各模块。</summary>
        private void Update()
        {
            Step(API.GameSessionRuntime.Pump, "GameSessionRuntime.Pump");
            Step(Magic.MagicModule.Update, "Magic.Update");
            Step(Map.MapModule.Update, "Map.Update");
        }

        /// <summary>所有 Update 跑完之后再泵一次，此时读相机位置、角色坐标等"别人算完的结果"才准。</summary>
        private void LateUpdate()
        {
            Step(API.GameSessionRuntime.PumpLate, "GameSessionRuntime.PumpLate");
            Step(Drawing.Internal.DrawingSurfaceRegistry.LateUpdate, "Drawing follow");
            Step(Map.MapModule.LateUpdate, "Map.LateUpdate");
        }

        /// <summary>
        /// 每帧子步骤的异常隔离：一个抛异常只上报，后面的照常执行，不会整帧跳过。
        /// 传入的都是静态方法组，C# 会缓存委托，每帧不分配。
        /// </summary>
        static void Step(Action step, string what)
        {
            try
            {
                step();
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, what);
            }
        }

        private const string Logo = """

                 ######   ########      ###     ########   ##        ########
                ##    ##  ##     ##    ## ##    ##     ##  ##        ##
                ##        ##     ##   ##   ##   ##     ##  ##        ##
                ##        ########   ##     ##  ##     ##  ##        ######
                ##        ##   ##    #########  ##     ##  ##        ##
                ##    ##  ##    ##   ##     ##  ##     ##  ##        ##
                 ######   ##     ##  ##     ##  ########   ########  ########

                               by Alon_ · github.com/AAAA9731
                """;
    }
}
