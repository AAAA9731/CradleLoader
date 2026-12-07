namespace CradleLoader.Infra
{
    /// <summary>游戏内富文本用于渲染键位图标的转义标签；用于拼接操作提示行文本。</summary>
    public static class KeyHint
    {
        /// <summary>上方向键图标，即 <c>&lt;key ua/&gt;</c>。</summary>
        public const string Up = "<key ua/>";
        /// <summary>下方向键图标，即 <c>&lt;key da/&gt;</c>。</summary>
        public const string Down = "<key da/>";
        /// <summary>左方向键图标，即 <c>&lt;key la/&gt;</c>。</summary>
        public const string Left = "<key la/>";
        /// <summary>右方向键图标，即 <c>&lt;key ra/&gt;</c>。</summary>
        public const string Right = "<key ra/>";
        /// <summary>确认键图标，即 <c>&lt;key submit/&gt;</c>。</summary>
        public const string Submit = "<key submit/>";
        /// <summary>取消键图标，即 <c>&lt;key cancel/&gt;</c>。</summary>
        public const string Cancel = "<key cancel/>";
    }
}
