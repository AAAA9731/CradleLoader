using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace CradleLoader.Enums
{
    /// <summary>
    /// 原版常把枚举的成员数直接写成常量：<c>new T[7]</c>、<c>for (i = 0; i &lt; 7; i++)</c>。扩展了枚举之后这些地方都要换成
    /// <see cref="EnumExtender{TEnum}.Capacity"/>，这里提供 transpiler 里用的替换工具。
    /// </summary>
    public static class EnumTranspilers
    {
        /// <summary>
        /// 扩展后的容量，供 IL 里直接 <c>call</c>。登记表按枚举类型缓存在 <c>CapacityCache</c> 里，每次迭代不再查字典。
        /// </summary>
        public static int CapacityOf<TEnum>() where TEnum : struct, Enum
            => (CapacityCache<TEnum>.Extender ??= CLAPI.Enums.For<TEnum>()).Capacity;

        /// <summary>每个枚举类型一份的登记表缓存；<see cref="CLAPI.Enums"/> 对同一类型总返回同一个实例，缓存不会过期。</summary>
        static class CapacityCache<TEnum> where TEnum : struct, Enum
        {
            internal static EnumExtender<TEnum> Extender;
        }

        /// <summary>
        /// 把 <paramref name="code"/> 里所有加载整数常量 <paramref name="constant"/> 的指令换成 <c>call CapacityOf&lt;TEnum&gt;()</c>（原地改，跳转标签保留）。
        /// 返回替换个数；调用方应核对个数与原版 IL 一致，对不上说明原版改了、不该继续打补丁。
        /// </summary>
        public static int ReplaceConstantWithCapacity<TEnum>(IList<CodeInstruction> code, int constant) where TEnum : struct, Enum
        {
            MethodInfo capacity = AccessTools.Method(typeof(EnumTranspilers), nameof(CapacityOf)).MakeGenericMethod(typeof(TEnum));
            int replaced = 0;
            foreach (CodeInstruction instruction in code)
            {
                // LoadsConstant 还认 ldc.i8，这里只替换 int 常量：换成返回 int 的 call 会和 long 的栈类型对不上。
                if (instruction.opcode != OpCodes.Ldc_I8 && instruction.LoadsConstant(constant))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = capacity;
                    replaced++;
                }
            }

            return replaced;
        }

        /// <summary>
        /// 同 <see cref="ReplaceConstantWithCapacity{TEnum}(IList{CodeInstruction}, int)"/>，但替换个数必须等于 <paramref name="expected"/>，否则抛异常
        /// （Harmony 会因此放弃这个补丁，而不是带着半改的 IL 跑起来）。
        /// </summary>
        public static void ReplaceConstantWithCapacity<TEnum>(IList<CodeInstruction> code, int constant, int expected, string where)
            where TEnum : struct, Enum
        {
            int replaced = ReplaceConstantWithCapacity<TEnum>(code, constant);
            if (replaced != expected)
            {
                throw new InvalidOperationException(
                    $"Expected {expected} occurrence(s) of the constant {constant} ({typeof(TEnum).Name} count) in {where}, found {replaced}; the game code changed.");
            }
        }
    }
}
