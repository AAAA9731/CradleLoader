using System;
using HarmonyLib;
using nel;
using PixelLiner.PixelLinerLib;

namespace CradleLoader.Save.Patch
{
    /// <summary>原版读完存档后，从同一份字节的末尾读模组存档数据。<c>readBinaryContent</c> 是 private，按名字挂。</summary>
    [HarmonyPatch(typeof(COOK), "readBinaryContent",
        new[] { typeof(ByteArray), typeof(SVD.sFile), typeof(NelM2DBase) })]
    internal static class Patch_COOK_readBinaryContent
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.First)]
        static void Postfix(bool __result, ByteArray Ba)
        {
            // 原版读档失败时 initGameScene 会落回 newGame，那边统一重置。
            if (!__result || Ba == null)
            {
                return;
            }

            try
            {
                // ByteArray 的底层数组通常比有效长度长，按 Length 截。
                if (Ba.Length > int.MaxValue)
                {
                    throw new InvalidOperationException($"The save is {Ba.Length} bytes long, too large to read.");
                }

                SaveRuntime.Load(Ba.bytes, (int)Ba.Length);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "reading mod save data from the vanilla save");
            }
        }
    }
}
