using System;
using evt;
using HarmonyLib;
using nel;
using XX;

namespace CradleLoader.Events
{
    // Dispatch point for event commands. NelM2DEventListener is the map event listener; both methods are hooked on it.
    // EvtRead is called line by line at run time; EvtCacheRead is called during preread, where TX_LOAD and PIC_LOAD are handled.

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
                        // Back to vanilla; if vanilla does not recognize it, it is reported as an unknown command.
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
