using System;

namespace CradleLoader.Diagnostics
{
    /// <summary>
    /// <see cref="Infra.HealthAPI.Activity"/> 返回的面包屑作用域。是 struct，用 <c>using</c> 时不装箱；Dispose 时用令牌结束对应的那一段。
    /// 默认值（backend 为 null）的 Dispose 什么都不做。
    /// </summary>
    public readonly struct ActivityScope : IDisposable
    {
        readonly IDiagnosticsBackend backend;
        readonly int token;

        internal ActivityScope(IDiagnosticsBackend backend, int token)
        {
            this.backend = backend;
            this.token = token;
        }

        public void Dispose() => backend?.EndActivity(token);
    }
}
