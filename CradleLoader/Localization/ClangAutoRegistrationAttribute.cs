using System;

namespace CradleLoader.Localization
{
    /// <summary>
    /// Put on an <see cref="IClangRegistrar"/> implementation to take part in the automatic registration scan of <see cref="ClangRegistryScanner.ScanAll"/>.
    /// The marked type must have a parameterless constructor (may be non-public).
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class ClangAutoRegistrationAttribute : Attribute
    {
    }
}
