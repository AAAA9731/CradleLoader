using System;
using HarmonyLib;
using m2d;
using nel;

namespace CradleLoader.Map.Elements
{
    /// <summary>
    /// <c>NelM2DBase</c> 构造时把 <c>FnCreateLp</c> 设为原版工厂。这里在构造之后包一层：登记前缀优先，其余交回原版。
    /// 每层地图的标记点容器会复制这个委托，所以必须在地图读取之前完成。
    /// </summary>
    [HarmonyPatch(typeof(NelM2DBase), MethodType.Constructor, new[] { typeof(M2ImageContainer), typeof(bool) })]
    internal static class Patch_NelM2DBase_ctor_MapElements
    {
        [HarmonyPostfix]
        static void Postfix(NelM2DBase __instance)
        {
            try
            {
                M2LabelPoint.FnCreateLp original = __instance.FnCreateLp;
                __instance.FnCreateLp = (cmd, lay) => MapElementRegistry.TryCreate(cmd, lay) ?? original(cmd, lay);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, "CradleLoader.Map.Elements label point factory");
            }
        }
    }
}
