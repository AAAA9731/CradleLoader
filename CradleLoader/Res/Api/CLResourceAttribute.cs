using System;

namespace CradleLoader.Res
{
    /// <summary>
    /// 标在 static 字段上，声明"资源加载完成后自动填入这个字段"；字段类型决定资源种类（<c>byte[]</c>/<c>Texture2D</c>/<c>XX.MImage</c>/<c>PxlsCharacterHandle</c>/<c>AudioClip</c>/<c>VideoHandle</c>），类本身必须先打 <see cref="CLResourceFolderAttribute"/>，否则不会被 <see cref="Runtime.AutoBindScanner"/> 自动绑定（只记警告）。
    /// 填入方式等价于 <see cref="ModResources.Own"/>：取一次、不释放，生命周期与模组绑定。
    /// </summary>
    /// <example>
    /// <code>
    /// // 假设这个模组的 dll 是 plugins/WNMN/WeNeedMoreNoels.dll，
    /// // 那么这个类的资源就放在 plugins/WNMN/pics/ 下（比如 pics/preview_noel00.png）。
    /// [CLResourceFolder("pics")]
    /// static class MyImages
    /// {
    ///     [CLResource("preview_noel00")]
    ///     public static Texture2D PreviewNoel;
    ///
    ///     [CLResource("multiplayer")]
    ///     public static XX.MImage MultiplayerImage;
    /// }
    ///
    /// // 另一组资源放在 plugins/WNMN/audio/ 下（比如 audio/hit.wav）。
    /// [CLResourceFolder("audio")]
    /// static class MySounds
    /// {
    ///     [CLResource("hit")]
    ///     public static AudioClip HitSfx;
    /// }
    ///
    /// // 启动时自动填好，不用在 Awake 里写代码，之后直接用 MyImages.PreviewNoel / MySounds.HitSfx。
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
    public sealed class CLResourceAttribute : Attribute
    {
        /// <summary>声明这个字段要填入的资源，<paramref name="path"/> 相对类上 <see cref="CLResourceFolderAttribute"/> 指定的文件夹。</summary>
        public CLResourceAttribute(string path)
        {
            Path = path;
        }

        /// <summary>挂载相对路径，扩展名可省略（按字段类型对应的 Kind 探测）。</summary>
        public string Path { get; }
    }
}
