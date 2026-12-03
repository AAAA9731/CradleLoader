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
    /// 按方法名取某个类型自己声明的、有方法体的全部重载。两个游戏版本之间参数表有出入的写入方法（多了一个可选参数之类）
    /// 按名字取就不用分版本写签名。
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

    // ── 世界重建 ─────────────────────────────────────────────────────────────

    /// <summary>新游戏与读档整体重建世界：期间各项状态只记录不发布，结束时把当前值记成新基线。</summary>
    [HarmonyPatch]
    internal static class Patch_COOK_Rebuild_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods() => WriteTargets.Declared(typeof(COOK), "newGame", "readBinaryContent");

        [HarmonyPrefix]
        static void Prefix() => GameStateWatch.BeginRebuild();

        [HarmonyFinalizer]
        static void Finalizer() => GameStateWatch.EndRebuild();
    }

    // ── 资源就绪 ─────────────────────────────────────────────────────────────

    /// <summary><c>MTRX.loaded</c> 只在这个 getter 里一步步推进，推到最后一步时返回 <c>true</c>。</summary>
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

    // ── 世界状态 ─────────────────────────────────────────────────────────────

    /// <summary>
    /// <c>NightController</c> 里所有改昼夜/危险度/天气的方法。夜晚程度渐变时 <c>run</c> 每帧改 <c>night_level</c>，
    /// 改完都紧跟一次 <c>fineLevel</c>，所以打 <c>fineLevel</c> 就接住了渐变的每一步。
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

    // ── 语言 ────────────────────────────────────────────────────────────────

    /// <summary>切语言的入口 <c>TX.changeFamily</c>、重读文本的 <c>TX.reloadTx</c>，以及启动时读配置顺带套用语言的 <c>CFG.readBinary</c>。</summary>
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

    // ── 货币 ────────────────────────────────────────────────────────────────

    /// <summary>
    /// 每种货币一个 <c>CoinEntry</c>，余额只在它自己这几个方法里改。临时条目（<c>_TEMPORARY</c>）也走这里，
    /// 但比对读的是三种正式货币的余额，临时条目变了不会有回调。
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

    // ── 音量 ────────────────────────────────────────────────────────────────

    /// <summary>
    /// 四个音量 setter，加上原版仅有的两处调用方（选项菜单的滑条、启动读配置）：setter 很短，万一被内联，外层这两处照样接得住。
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

    // ── BGM ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// 换曲 <c>BGM.replace</c>、初始化 <c>initBgm</c>、前台播放器卸掉曲目 <c>BgmPlayer.releaseSheets</c>，
    /// 以及原版每帧的 <c>BGM.runBGM</c>：CRI 播放器自己播完/开播没有托管层写入点，只能在原版的 BGM 帧更新里跟着读。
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

    // ── 追踪任务 ────────────────────────────────────────────────────────────

    /// <summary>
    /// 原版改任务列表、改追踪标记的方法都会把"顶上那条任务"标脏：<c>QuestTracker</c> 自己的这几个，
    /// 加上任务卡片上点"追踪"的 <c>UiQuestCard.fnClickTrackingStart</c>（它直接改 <c>tracking</c> 再标脏）。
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

    // ── 插件 ────────────────────────────────────────────────────────────────

    /// <summary>
    /// "获得"取决于强化品存储里有没有这件物品，"启用"取决于它的 grade：
    /// 存储增删物品的方法、<c>ObtainInfo.changeGradeForPrecious</c>（<c>ENHA</c> 开关插件、超槽位时关掉都走它），
    /// 以及 <c>ENHA</c> 自己的入口。所有存储都走这些方法，比对只看已经建过包装器的插件，开销与存储无关。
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

    // ── 技能 ────────────────────────────────────────────────────────────────

    /// <summary>
    /// <c>visible</c>/<c>manip_bits</c> 是字段没法直接打，打改它们的方法：<c>PrSkill</c> 的获得/移除/启用 setter，
    /// <c>SkillManager</c> 的新游戏与读档，技能菜单里改启用和操作方式的几个方法（其中 <c>deactivateManip</c> 绕过 setter 直接清启用位），
    /// 以及道场学技能。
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

    // ── 输入 ────────────────────────────────────────────────────────────────

    /// <summary>
    /// 按键槽 <c>KEY.mv*</c> 只在原版每帧的 <c>KEY.updatePressing</c> 里随实际按键更新，
    /// 另有一组清按键的方法（失焦、切菜单、强制清除）会让按住变成松开，<c>IN.clearKeyState</c> 直接改槽位。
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

    // ── 外部暂停 ────────────────────────────────────────────────────────────

    /// <summary>
    /// 转场停世界存在 <c>transfer_mode</c> 里，唯一的存储点是它的 setter（<c>NelM2DBase</c> 覆写了 setter 并调 base）；
    /// 冻结器暂停只在 <c>M2FreezeCamera.activate</c> 开始、在 <c>deactivate</c> 结束（0.30 另有 <c>eventAbort</c> 也走 deactivate）。
    /// </summary>
    [HarmonyPatch]
    internal static class Patch_ExternalStop_Writes_StateWatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodBase method in WriteTargets.Setters(typeof(NelM2DBase), "transfer_mode"))
            {
                yield return method;
            }

            foreach (MethodBase method in WriteTargets.Declared(typeof(M2FreezeCamera), "activate", "deactivate", "eventAbort"))
            {
                yield return method;
            }
        }

        [HarmonyPrefix]
        static void Prefix() => ExternalStopWatch.Instance.Enter();

        [HarmonyFinalizer]
        static void Finalizer() => ExternalStopWatch.Instance.Exit();
    }

    // ── 角色状态与生死 ───────────────────────────────────────────────────────

    /// <summary>
    /// 玩家与敌人的状态、生死在这些方法里改：
    /// <list type="bullet">
    /// <item>玩家状态只在 <c>PR.changeState(STATE, STATE)</c> 里写；敌人状态在 <c>NelEnemy.changeState</c>/<c>changeStateToDie</c>/<c>prepareVanish</c>。</item>
    /// <item>扣血 <c>M2Attackable.applyHpDamage</c>（双方共用，死亡判定也在里面）。</item>
    /// <item>玩家回血/复活：<c>PR.cureHp</c>、<c>recoverFromGameOver</c>、<c>executeScapecatRespawn</c>、带死亡状态重新出现的 <c>appear</c>、
    /// 调试改血，以及 <c>PRNoel</c> 的新游戏与读档。</item>
    /// <item>敌人：回血、吸收、解除狂暴、死亡演出（<c>initDeathEffect</c> 把血清零）。</item>
    /// </list>
    /// 只比对已经建过包装器的实例。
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

        [HarmonyPostfix]
        static void Postfix(object __instance)
        {
            try
            {
                bool publish = !GameStateWatch.Rebuilding;
                switch (__instance)
                {
                    case PR pr:
                        GamePlayer.Peek(pr)?.ObserveState(publish);
                        break;
                    case NelEnemy enemy:
                        GameEnemy.Peek(enemy)?.ObserveState(publish);
                        break;
                }
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "Actor state changed");
            }
        }
    }
}
