namespace CradleLoader.Localization
{
    /// <summary>
    /// Implemented by registration classes generated from <c>.clang</c>: hands this file's keys/strings to
    /// <see cref="ClangRuntime.Register"/>. See <see cref="ClangAutoRegistrationAttribute"/>.
    /// </summary>
    public interface IClangRegistrar
    {
        /// <summary>Registers all strings of this <c>.clang</c> in the string table.</summary>
        void Register();
    }
}
