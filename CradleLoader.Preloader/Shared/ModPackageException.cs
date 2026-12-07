using System;

namespace CradleLoader.Loader.Packages
{
    /// <summary>A problem with the mod package itself (bad manifest, corrupted package, invalid entry class, etc.); <see cref="Exception.Message"/> is recorded as is as the reason the package was not installed.</summary>
    internal sealed class ModPackageException : Exception
    {
        internal ModPackageException(string message) : base(message) { }

        internal ModPackageException(string message, Exception innerException) : base(message, innerException) { }
    }
}
