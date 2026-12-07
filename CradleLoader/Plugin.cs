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

            // Settings only load in Start, so the console can only open then: store startup warnings and errors first and add them when the console first opens.
            DevConsole.ConsoleLog.StartBuffering();

            // When the game version differs from the build target nothing starts: modules, patches and per-frame pumps could all touch changed game members.
            // The notice is drawn by another component (GameVersionNotice); once this component is disabled, Start, Update and LateUpdate are no longer called.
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

            // Install global error capture first, so a failure in any later step leaves a record.
            Errors.ErrorCapture.Install();

            // Failing to create folders must not sink the whole Awake; otherwise Unity never calls Start and no subsystem comes up.
            CLAPI.Errors.Guard(
                CLAPI.Paths.EnsureDirectories,
                "creating the CradleLoader directory structure");

            // The preloader has installed mod packages into plugins, and BepInEx loads them after this plugin; read the state file now to build the package list, so mods can find their own package in Awake.
            CLAPI.Errors.Guard(Loader.Packages.ModPackageLoader.Install, "installing the mod package loader");

            // Built-in strings (all string tables of the core and modules) are registered once in Awake, before any .clang, so they can be looked up at any time afterwards.
            Localization.BuiltinTexts.RegisterAll();

            harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            PatchAllIndividually();

            Logger.LogMessage(Logo);
        }

        /// <summary>Applies Harmony patches class by class instead of one <c>PatchAll()</c>: the latter is all or nothing, so one broken patch would keep every other subsystem from coming up; class by class, a broken one reports an error and is skipped while the rest work.</summary>
        private void PatchAllIndividually()
        {
            int applied = 0;

            foreach (Type type in CLAPI.Types.Of(typeof(Plugin).Assembly))
            {
                try
                {
                    // For types without [HarmonyPatch], Patch() is a no-op.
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
        /// Modules initialize here: all plugins have run Awake, so scanning mod content misses nothing. The order follows dependencies: <c>[CLSaveData]</c> is registered first, Magic images need Res;
        /// settings are scanned last, so <c>[CLSetting]</c> fields still hold defaults during each module's Initialize; to act after values load, use <see cref="Settings.CLSettingGroupAttribute.OnLoaded"/>.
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

            // All content is registered; finally notify each mod package's entry class.
            CLAPI.Errors.Guard(Loader.Packages.ModPackageLoader.NotifyDataLoaded, "notifying mod packages that data is loaded");
        }

        /// <summary>CradleLoader's own per-frame dispatch point: first dispatches callbacks that patches queued on the spot in game, then advances each module.</summary>
        private void Update()
        {
            Step(API.GameSessionRuntime.Pump, "GameSessionRuntime.Pump");
            Step(Magic.MagicModule.Update, "Magic.Update");
            Step(Map.MapModule.Update, "Map.Update");
        }

        /// <summary>Pumps once more after all Updates have run, when "results others computed" such as camera position and character coordinates are final.</summary>
        private void LateUpdate()
        {
            Step(API.GameSessionRuntime.PumpLate, "GameSessionRuntime.PumpLate");
            Step(Drawing.Internal.DrawingSurfaceRegistry.LateUpdate, "Drawing follow");
            Step(Map.MapModule.LateUpdate, "Map.LateUpdate");
        }

        /// <summary>
        /// Per-frame sub-step exception isolation: one that throws is only reported, the following ones still run, and the frame is not skipped.
        /// Everything passed in is a static method group, which C# caches as a delegate, so nothing is allocated per frame.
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
