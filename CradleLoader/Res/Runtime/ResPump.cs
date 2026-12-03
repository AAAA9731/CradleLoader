using System;
using UnityEngine;

namespace CradleLoader.Res.Runtime
{
    /// <summary>
    /// 素材系统的每帧泵，挂在 <see cref="ResHost"/> 上。订阅 <see cref="Tick"/> 的各方共用同一份 <see cref="FrameBudget"/>。
    /// </summary>
    internal sealed class ResPump : MonoBehaviour
    {
        private readonly FrameBudget budget = new FrameBudget();

        /// <summary>每帧触发一次，携带本帧时间预算；订阅方应在 <see cref="FrameBudget.HasTimeLeft"/> 为 false 时提前返回。</summary>
        internal static event Action<FrameBudget> Tick;

        private void Update()
        {
            // 先执行终结器排过来的动作。
            MainThreadDispatcher.Drain();

            budget.Begin(Settings.CLSettings.ResFrameBudgetMilliseconds);

            try
            {
                Tick?.Invoke(budget);
            }
            catch (Exception ex)
            {
                Plugin.Logger.LogError($"[CradleLoader.Res] A ResPump.Tick subscriber threw an exception: {ex}");
            }
        }
    }
}
