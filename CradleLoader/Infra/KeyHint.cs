namespace CradleLoader.Infra
{
    /// <summary>Escape tags that render key icons in the game's rich text; used to build action hint lines.</summary>
    public static class KeyHint
    {
        /// <summary>Up arrow key icon, i.e. <c>&lt;key ua/&gt;</c>.</summary>
        public const string Up = "<key ua/>";
        /// <summary>Down arrow key icon, i.e. <c>&lt;key da/&gt;</c>.</summary>
        public const string Down = "<key da/>";
        /// <summary>Left arrow key icon, i.e. <c>&lt;key la/&gt;</c>.</summary>
        public const string Left = "<key la/>";
        /// <summary>Right arrow key icon, i.e. <c>&lt;key ra/&gt;</c>.</summary>
        public const string Right = "<key ra/>";
        /// <summary>Submit key icon, i.e. <c>&lt;key submit/&gt;</c>.</summary>
        public const string Submit = "<key submit/>";
        /// <summary>Cancel key icon, i.e. <c>&lt;key cancel/&gt;</c>.</summary>
        public const string Cancel = "<key cancel/>";
    }
}
