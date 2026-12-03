using System;
using HarmonyLib;
using nel;
using PixelLiner.PixelLinerLib;
using CradleLoader.Save.Runtime;

namespace CradleLoader.Save.Integration
{
    /// <summary>
    /// 手动保存和自动保存共同的序列化入口。Prefix 冻结注册，Postfix 把模组数据容器
    /// 追加在原版数据之后。
    /// </summary>
    /// <remarks>
    /// 优先级取 <see cref="Priority.First"/>：别的模组若也在这里挂 Postfix，看到的应是追加完成、长度已是最终值的字节。
    /// </remarks>
    [HarmonyPatch(typeof(COOK), nameof(COOK.createBinary),
        new[] { typeof(ByteArray), typeof(SVD.sFile), typeof(NelM2DBase), typeof(bool), typeof(bool) })]
    internal static class Patch_COOK_createBinary
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        static void Prefix()
        {
            // 保存一旦开始，分区名单就不能再变了，否则同一局里两次存档的分区集合会不一致。
            SaveRuntime.Instance.Freeze();
        }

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
                SaveIntegration.Append(__result);
                SaveGate.Clear(__result);
            }
            catch (Exception ex)
            {
                // 追加失败时绝不能让这份半成品落盘：污染它，SVD.saveBinary 会认出来并拒绝写入。
                SaveGate.Poison(__result, $"模组存档数据序列化失败，已阻止覆盖存档：{ex.Message}");
                CLAPI.Errors.Report(ex, "appending mod save data to the vanilla save");
            }
        }
    }
}
