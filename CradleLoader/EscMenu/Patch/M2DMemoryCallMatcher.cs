using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using m2d;

namespace CradleLoader.EscMenu.Patch
{
    /// <summary>
    /// ESC 菜单的两个转译补丁（<c>Patch_UiGameMenu_activate_GameMenuWorldPause</c> 与 <c>Patch_UiGameMenu_deactivate_GameMenuWorldPause</c>）
    /// 共用的目标匹配：认出 <c>M2DBase</c> 上只带一个 <c>bool</c> 参数的 <c>PauseMem</c>/<c>ResumeMem</c> 调用。
    /// </summary>
    internal static class M2DMemoryCallMatcher
    {
        /// <summary>指令是否为对 <paramref name="methodName"/> 的调用：方法声明在 <c>M2DBase</c>（或其子类）上，且只接受一个 <c>bool</c>。</summary>
        internal static bool IsMemoryCall(CodeInstruction instruction, string methodName)
        {
            if (instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt)
                return false;

            if (!(instruction.operand is MethodInfo method) || method.Name != methodName)
                return false;

            ParameterInfo[] parameters = method.GetParameters();
            return method.DeclaringType != null
                && typeof(M2DBase).IsAssignableFrom(method.DeclaringType)
                && parameters.Length == 1
                && parameters[0].ParameterType == typeof(bool);
        }
    }
}
