using System;

namespace CradleLoader.Res
{
    /// <summary>
    /// 标在 static 类上，声明该类里 <see cref="CLResourceAttribute"/> 字段的资源从哪个文件夹读取；
    /// <see cref="Folder"/> 在模组包里相对包的 <c>Res/</c>，在普通 BepInEx 插件里相对 dll 所在目录。只有打了此特性的类会被 <see cref="Runtime.AutoBindScanner"/> 自动绑定；
    /// 也可以不用特性，改用 <see cref="ModResources.MountDefault"/>/<see cref="ModResources.BindStaticFields(Type)"/> 手动控制。
    /// </summary>
    /// <example>
    /// <code>
    /// [CLResourceFolder("pics")]
    /// static class MyImages
    /// {
    ///     [CLResource("preview_noel00")]
    ///     public static Texture2D PreviewNoel;
    /// }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class CLResourceFolderAttribute : Attribute
    {
        /// <summary>声明这个类的资源文件夹，<paramref name="folder"/> 的基准目录见 <see cref="Folder"/>。</summary>
        public CLResourceFolderAttribute(string folder)
        {
            Folder = folder;
        }

        /// <summary>模组包里相对包的 <c>Res/</c>；普通 BepInEx 插件里相对 dll 所在目录。</summary>
        public string Folder { get; }
    }
}
