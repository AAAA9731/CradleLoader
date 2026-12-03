using System;

namespace CradleLoader.Loader.Packages
{
    /// <summary>模组包自身的问题（清单写错、包损坏、入口类不合规等）；<see cref="Exception.Message"/> 会原样记进 <see cref="ModPackage.Problem"/>。</summary>
    internal sealed class ModPackageException : Exception
    {
        internal ModPackageException(string message) : base(message) { }

        internal ModPackageException(string message, Exception innerException) : base(message, innerException) { }
    }
}
