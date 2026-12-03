using System;
using HarmonyLib;
using nel;
using PixelLiner.PixelLinerLib;

namespace CradleLoader.Save.Patch
{
    /// <summary>
    /// 手动存档和自动存档都经 <c>COOK.createBinary</c> 序列化，这里把模组存档数据追加在原版数据之后。
    /// 原版读档读完自己的最后一个字段就返回、不检查是否到了末尾，所以追加的部分对原版不可见。
    /// </summary>
    /// <remarks>优先级 First：别的模组在这里挂的后缀看到的是追加后的最终长度。</remarks>
    [HarmonyPatch(typeof(COOK), nameof(COOK.createBinary),
        new[] { typeof(ByteArray), typeof(SVD.sFile), typeof(NelM2DBase), typeof(bool), typeof(bool) })]
    internal static class Patch_COOK_createBinary
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.First)]
        static void Postfix(ByteArray __result)
        {
            if (__result == null)
            {
                return;
            }

            try
            {
                // 整个容器先在内存里拼好再一次写入，出错时原版数据不受影响。
                byte[] container = SaveRuntime.BuildContainer();
                __result.position = __result.Length;
                __result.writeBytes(container);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "appending mod save data to the vanilla save");
            }
        }
    }
}
