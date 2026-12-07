using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using m2d;
using nel;
using nel.mgm.dojo;
using XX;
using CradleLoader.API;

namespace CradleLoader.API.Patch
{
    /// <summary>
    /// Gets all overloads with bodies that a type itself declares under a method name. Write methods whose parameter lists differ between the two game versions (an extra optional parameter and the like)
    /// can then be taken by name without per-version signatures.
    /// </summary>
    internal static class WriteTargets
    {
        internal static IEnumerable<MethodBase> Declared(Type type, params string[] names)
        {
            if (type == null)
            {
                yield break;
            }

            var wanted = new HashSet<string>(names, StringComparer.Ordinal);
            foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
            {
                if (wanted.Contains(method.Name) && !method.IsAbstract && !method.ContainsGenericParameters
                    && method.GetMethodBody() != null)
                {
                    yield return method;
                }
            }
        }

        internal static IEnumerable<MethodBase> Setters(Type type, params string[] properties)
        {
            foreach (string property in properties)
            {
                MethodInfo setter = AccessTools.PropertySetter(type, property);
                if (setter != null && setter.DeclaringType == type)
                {
                    yield return setter;
                }
            }
        }
    }

    // -- World rebuild -------------------------------------------------------------

    /// <summary>New game and load rebuild the whole world: states are recorded but not published meanwhile, and at the end the current values become the new baseline.</summary>
    [HarmonyPatch]
    internal static class Patch_COOK_Rebuild_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods() => WriteTargets.Declared(typeof(COOK), "newGame", "readBinaryContent");

        [HarmonyPrefix]
        static void Prefix() => GameStateWatch.BeginRebuild();

        [HarmonyFinalizer]
        static void Finalizer() => GameStateWatch.EndRebuild();
    }

    // -- Asset readiness -------------------------------------------------------------

    /// <summary><c>MTRX.loaded</c> advances step by step only in this getter, which returns <c>true</c> at the last step.</summary>
    [HarmonyPatch(typeof(MTRX), nameof(MTRX.prepared), MethodType.Getter)]
    internal static class Patch_MTRX_prepared_Ready
    {
        [HarmonyPostfix]
        static void Postfix(bool __result)
        {
            if (__result)
            {
                GameSessionRuntime.OnAssetsReady();
            }
        }
    }

    // -- World state -------------------------------------------------------------

    /// <summary>
    /// All methods in <c>NightController</c> that change day/night, danger level or weather. While night level fades, <c>run</c> changes <c>night_level</c> every frame,
    /// always followed by one <c>fineLevel</c>, so patching <c>fineLevel</c> catches every step of the fade.
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_NightController_Writes_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods() => WriteTargets.Declared(typeof(NightController),
            "clearWithoutNightLevel", "clearWeather", "clear", "SummonerDefeated", "weatherShuffle",
            "addAdditionalDangerLevel", "setAdditionalDangerLevelManual", "readBinaryFrom", "initTemporaryWeather",
            "applyWeatherDebug", "applyDangerousFromEvent", "changeTo", "fineLevel");

        [HarmonyPrefix]
        static void Prefix() => WorldStateWatch.Instance.Enter();

        [HarmonyFinalizer]
        static void Finalizer() => WorldStateWatch.Instance.Exit();
    }

    // -- Language ----------------------------------------------------------------

    /// <summary>The language-switch entry <c>TX.changeFamily</c>, text reload <c>TX.reloadTx</c>, and <c>CFG.readBinary</c>, which applies the language while reading config at startup.</summary>
    [HarmonyPatch]
    internal static class Patch_TX_Locale_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodBase method in WriteTargets.Declared(typeof(TX), "changeFamily", "reloadTx"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(CFG), "readBinary"))
            {
                yield return method;
            }
        }

        [HarmonyPrefix]
        static void Prefix() => LocaleWatch.Instance.Enter();

        [HarmonyFinalizer]
        static void Finalizer() => LocaleWatch.Instance.Exit();
    }

    // -- Currency ----------------------------------------------------------------

    /// <summary>
    /// One <c>CoinEntry</c> per currency; balances change only in these few methods of its own. Temporary entries (<c>_TEMPORARY</c>) go through here too,
    /// but comparison reads the balances of the three real currencies, so changes to temporary entries fire no callback.
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_CoinEntry_Writes_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods()
            => WriteTargets.Declared(typeof(CoinEntry), "newGame", "Add", "Reduce", "Clear", "Set", "readBinaryFrom");

        [HarmonyPrefix]
        static void Prefix() => MoneyWatch.Instance.Enter();

        [HarmonyFinalizer]
        static void Finalizer() => MoneyWatch.Instance.Exit();
    }

    // -- Volume ----------------------------------------------------------------

    /// <summary>
    /// The four volume setters, plus their only two vanilla callers (options menu sliders, config reading at startup): the setters are tiny, so if they get inlined the two outer callers still catch it.
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_SND_Volume_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodBase method in WriteTargets.Setters(typeof(SND), "volume", "voice_volume", "bgm_volume", "master_volume"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(UiCFG), "changeConfigValue"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(CFG), "readBinary"))
            {
                yield return method;
            }
        }

        [HarmonyPrefix]
        static void Prefix() => VolumeWatch.Instance.Enter();

        [HarmonyFinalizer]
        static void Finalizer() => VolumeWatch.Instance.Exit();
    }

    // -- BGM -----------------------------------------------------------------

    /// <summary>
    /// Track change <c>BGM.replace</c>, initialization <c>initBgm</c>, foreground player unloading its track <c>BgmPlayer.releaseSheets</c>,
    /// and the game's per-frame <c>BGM.runBGM</c>: the CRI player finishing/starting on its own has no managed write point, so it can only be read along in the game's BGM frame update.
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_BGM_Writes_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodBase method in WriteTargets.Declared(typeof(BGM), "replace", "initBgm", "runBGM"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(AccessTools.Inner(typeof(BGM), "BgmPlayer"), "releaseSheets"))
            {
                yield return method;
            }
        }

        [HarmonyPrefix]
        static void Prefix() => MusicWatch.Instance.Enter();

        [HarmonyFinalizer]
        static void Finalizer() => MusicWatch.Instance.Exit();
    }

    // -- Tracked quest ------------------------------------------------------------

    /// <summary>
    /// Vanilla methods that change the quest list or tracking flags all mark "the top quest" dirty: these few in <c>QuestTracker</c> itself,
    /// plus <c>UiQuestCard.fnClickTrackingStart</c> for clicking "Track" on a quest card (it changes <c>tracking</c> directly and then marks dirty).
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_QuestTracker_Focus_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodBase method in WriteTargets.Declared(typeof(QuestTracker),
                "newGame", "readBinaryFrom", "updateQuest", "remove", "ProgressAnounce", "setFocusedQuest"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(UiQuestCard), "fnClickTrackingStart"))
            {
                yield return method;
            }
        }

        [HarmonyPrefix]
        static void Prefix() => FocusedQuestWatch.Instance.Enter();

        [HarmonyFinalizer]
        static void Finalizer() => FocusedQuestWatch.Instance.Exit();
    }

    // -- Plugins ----------------------------------------------------------------

    /// <summary>
    /// "Obtained" depends on whether the item is in enhancer storage, "enabled" on its grade:
    /// the storage's add/remove methods, <c>ObtainInfo.changeGradeForPrecious</c> (used by <c>ENHA</c> to toggle plugins and to turn them off when over the slot limit),
    /// and <c>ENHA</c>'s own entries. All storages go through these methods; comparison is skipped outright when nobody subscribes to <c>EnhancerChanged</c>.
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_Enhancer_Writes_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodBase method in WriteTargets.Declared(typeof(ItemStorage),
                "Add", "Reduce", "readBinaryFrom", "clearAllItems", "fineRows", "AddInfo", "copyFrom", "changeGradeForPrecious"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(ItemStorage.ObtainInfo), "changeGradeForPrecious"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(ENHA), "attachEnhancer", "fineEnhancerStorage", "newGame"))
            {
                yield return method;
            }
        }

        [HarmonyPrefix]
        static void Prefix() => EnhancerStateWatch.Instance.Enter();

        [HarmonyFinalizer]
        static void Finalizer() => EnhancerStateWatch.Instance.Exit();
    }

    // -- Skills ----------------------------------------------------------------

    /// <summary>
    /// <c>visible</c>/<c>manip_bits</c> are fields and cannot be patched directly, so the methods that change them are patched: <c>PrSkill</c>'s obtain/remove/enable setters,
    /// <c>SkillManager</c>'s new game and load, the skill menu methods that change enabled state and control mode (of which <c>deactivateManip</c> clears the enabled bit directly, bypassing the setter),
    /// and learning skills at the dojo.
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_Skill_Writes_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodBase method in WriteTargets.Declared(typeof(PrSkill), "Obtain", "ReleaseObtain", "Show"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Setters(typeof(PrSkill), "enabled"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(SkillManager), "newGame", "readBinaryFrom"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(UiSkillManageBox),
                "fnSkillEnableChanged", "fnClickCheckboxEnable", "fnClickManipRow", "deactivateManip"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(MgmDojo), "learnSkill"))
            {
                yield return method;
            }
        }

        [HarmonyPrefix]
        static void Prefix() => SkillStateWatch.Instance.Enter();

        [HarmonyFinalizer]
        static void Finalizer() => SkillStateWatch.Instance.Exit();
    }

    // -- Input ----------------------------------------------------------------

    /// <summary>
    /// Key slots <c>KEY.mv*</c> are updated from actual key presses only in the game's per-frame <c>KEY.updatePressing</c>;
    /// a separate group of key-clearing methods (focus loss, menu switch, forced clear) turns holds into releases, and <c>IN.clearKeyState</c> changes slots directly.
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_KEY_Writes_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodBase method in WriteTargets.Declared(typeof(KEY),
                "updatePressing", "clearPress", "clearPushDown", "clearMagicPushDown", "clearMenuPushDown",
                "clearArrowPD", "clearAttackPushDown", "holdArrowInput", "clearCancelPushDown"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(IN), "clearKeyState"))
            {
                yield return method;
            }
        }

        [HarmonyPrefix]
        static void Prefix() => InputWatch.Instance.Enter();

        [HarmonyFinalizer]
        static void Finalizer() => InputWatch.Instance.Exit();
    }

    // -- Actor state and life/death -------------------------------------------------------

    /// <summary>
    /// The player's and enemies' state and life/death change in these methods:
    /// <list type="bullet">
    /// <item>Player state is written only in <c>PR.changeState(STATE, STATE)</c>; enemy state in <c>NelEnemy.changeState</c>/<c>changeStateToDie</c>/<c>prepareVanish</c>.</item>
    /// <item>HP damage <c>M2Attackable.applyHpDamage</c> (shared by both, death check included).</item>
    /// <item>Player healing/revival: <c>PR.cureHp</c>, <c>recoverFromGameOver</c>, <c>executeScapecatRespawn</c>, <c>appear</c> when reappearing with a death state,
    /// debug HP changes, and <c>PRNoel</c>'s new game and load.</item>
    /// <item>Enemies: healing, absorption, ending berserk, death animation (<c>initDeathEffect</c> zeroes HP).</item>
    /// </list>
    /// Brackets are opened per actor object (see <see cref="ActorStateWatch"/>) and not at all when nobody subscribes to the related events.
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_Actor_Writes_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodBase method in WriteTargets.Declared(typeof(M2Attackable), "applyHpDamage"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(PR),
                "changeState", "cureHp", "appear", "recoverFromGameOver", "executeScapecatRespawn", "debugSetHp"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(PRNoel), "newGame", "readBinaryFrom"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(NelEnemy),
                "changeState", "changeStateToDie", "prepareVanish", "initDeathEffect", "cureHp", "addHpWithAbsorbing", "quitOverDrive"))
            {
                yield return method;
            }
        }

        [HarmonyPrefix]
        static void Prefix(object __instance) => ActorStateWatch.Enter(__instance);

        [HarmonyFinalizer]
        static void Finalizer(object __instance) => ActorStateWatch.Exit(__instance);
    }
}
