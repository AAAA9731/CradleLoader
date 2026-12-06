using System;
using evt;
using HarmonyLib;
using nel;
using XX;

namespace CradleLoader.Events
{
    // 事件命令的分发点。NelM2DEventListener 是地图事件的监听器，两个方法都在它上面挂钩。
    // EvtRead 运行时逐行调用；EvtCacheRead 在预读时调用，TX_LOAD 和 PIC_LOAD 在这里处理。

    [HarmonyPatch(typeof(NelM2DEventListener), nameof(NelM2DEventListener.EvtRead))]
    internal static class EventReadHook
    {
        private static bool Prefix(StringHolder rER, ref bool __result)
        {
            try
            {
                string cmd = rER.cmd;
                if (string.IsNullOrEmpty(cmd))
                {
                    return true;
                }

                string key = cmd.ToUpperInvariant();
                if (key == EventCommandNames.TxLoad)
                {
                    TxLoadCommand.Handle(rER as CsvReader);
                    __result = true;
                    return false;
                }

                if (key == EventCommandNames.PicLoad)
                {
                    PicLoadCommand.Handle(rER);
                    __result = true;
                    return false;
                }

                if (key == EventCommandNames.RecipeUnlock)
                {
                    RecipeUnlockCommand.Handle(rER);
                    __result = true;
                    return false;
                }

                if (!EventCommandRegistry.TryGet(key, out EventCommand command))
                {
                    return true;
                }

                string[] args = EventLine.SplitArgs(rER);
                string where = EventLine.Where(rER);
                switch (EventCommandRegistry.Dispatch(command, args, where))
                {
                    case EventCommandResult.NotHandled:
                        // 交回原版，原版不认时按未知命令报错。
                        return true;
                    case EventCommandResult.Wait:
                        EV.initWaitFn(new ModCommandWait(command, args, where));
                        break;
                }

                __result = true;
                return false;
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "event command hook (EvtRead)");
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(NelM2DEventListener), nameof(NelM2DEventListener.EvtCacheRead))]
    internal static class EventCacheReadHook
    {
        private static bool Prefix(CsvReader rER, ref int __result)
        {
            try
            {
                string cmd = rER.cmd;
                if (string.IsNullOrEmpty(cmd))
                {
                    return true;
                }

                string key = cmd.ToUpperInvariant();
                if (key == EventCommandNames.TxLoad)
                {
                    TxLoadCommand.Handle(rER);
                    __result = 1;
                    return false;
                }

                if (key == EventCommandNames.PicLoad)
                {
                    PicLoadCommand.Handle(rER);
                    __result = 1;
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "event command hook (EvtCacheRead)");
                return true;
            }
        }
    }
}
