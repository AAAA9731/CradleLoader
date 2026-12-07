using System.Collections.Generic;

namespace CradleLoader.Localization
{
    /// <summary>
    /// For code generated from <c>.clang</c>; mods writing their own code use <c>CLAPI.Localization</c> (<see cref="LocalizationAPI"/>).
    /// The generated registration class calls <see cref="Register"/> during <see cref="ClangRegistryScanner.ScanAll"/> to register each Key's strings in CradleLoader's string table,
    /// and the generated properties call <see cref="Get"/> for values. Both methods just forward to <c>CLAPI.Localization</c>; lookup order and registration rules are as documented there.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static class ClangRuntime
    {
        /// <summary>
        /// Registers one Key's strings (<paramref name="values"/> should only contain languages enabled in the editor; language codes are case-insensitive).
        /// Behaves like <c>CLAPI.Localization.Register</c>: when the same Key is registered twice, the first is kept and a warning is logged.
        /// </summary>
        public static void Register(string key, string neutralValue, IReadOnlyDictionary<string, string> values)
        {
            CLAPI.Localization.Register(key, neutralValue, values);
        }

        /// <summary>
        /// Gets this Key's string in the current game language, the game's text table first, then the string table (same as <c>CLAPI.Localization.Get</c>).
        /// Returns <c>null</c> (not an empty string) when neither has it.
        /// </summary>
        public static string Get(string key)
        {
            return CLAPI.Localization.Get(key);
        }
    }
}
