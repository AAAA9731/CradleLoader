namespace CradleLoader.Magic.Authoring
{
    /// <summary>
    /// <c>.cmagic</c> 作者文件的格式版本。CradleToolkit 与游戏侧链接同一份文件，版本号只在这里定义一次。
    /// </summary>
    public static class MagicFormatVersion
    {
        /// <summary>当前写出的版本号。</summary>
        public const int Current = 1;

        /// <summary>能够读取的最低版本号。</summary>
        public const int Minimum = 1;

        /// <summary>版本号是否在 <see cref="Minimum"/> 到 <see cref="Current"/> 之间。</summary>
        public static bool IsReadable(int version) => version >= Minimum && version <= Current;
    }
}
