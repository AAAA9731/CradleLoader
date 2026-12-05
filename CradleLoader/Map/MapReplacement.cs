using System;
using System.Reflection;
using CradleLoader.Map.Authoring;
using CradleLoader.Map.Internal;
using m2d;

namespace CradleLoader.Map
{
    /// <summary>
    /// 一条地图替换规则的句柄，由 <see cref="MapAPI.Replace"/> 的登记方法返回。
    /// 规则的文档在登记时复制一份；<see cref="Dispose"/> 后规则失效。
    /// </summary>
    public sealed class MapReplacement : IDisposable
    {
        internal MapReplacement(string key, string owner, Assembly ownerAssembly, int priority, CmapDocument document)
        {
            Key = key;
            Owner = owner;
            OwnerAssembly = ownerAssembly;
            Priority = priority;
            Document = document;
        }

        /// <summary>被替换的地图 key。</summary>
        public string Key { get; }

        /// <summary>登记方程序集的模组名（取不到时用程序集名）。</summary>
        public string Owner { get; }

        /// <summary>优先级，同一 key 上数值大的胜出；同级时后登记的胜出。</summary>
        public int Priority { get; }

        /// <summary>文档带脚本时为 <c>true</c>，此时地图脚本（<c>.cmd</c>）也由这份脚本替换。</summary>
        public bool ReplacesScript => !string.IsNullOrEmpty(Document.Script);

        /// <summary>未释放且是该 key 上胜出的规则。</summary>
        public bool IsActive => !IsDisposed && MapReplaceRegistry.WinnerOf(Key) == this;

        /// <summary>已经 <see cref="Dispose"/>。</summary>
        public bool IsDisposed { get; private set; }

        /// <summary>最近一次编译失败的信息；编译成功后清空。</summary>
        public string LastError { get; internal set; }

        /// <summary>释放规则，幂等。须在主线程调用。</summary>
        public void Dispose() => MapReplaceRegistry.Dispose(this);

        internal CmapDocument Document { get; }

        /// <summary>登记方程序集；文档里的模组图片（<c>res:</c>）从它的 Res 目录读。</summary>
        internal Assembly OwnerAssembly { get; }

        internal void MarkDisposed() => IsDisposed = true;

        // 编译结果缓存：同一个世界内只编译一次，换世界后按新的 m2d 重编。
        internal byte[] CachedBody;
        internal M2DBase CachedFor;
    }
}
