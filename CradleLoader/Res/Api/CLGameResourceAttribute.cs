using System;

namespace CradleLoader.Res
{
    /// <summary>
    /// 标在 static 字段上，声明"借用原版已加载好的资源到这个字段"；与 <see cref="CLResourceAttribute"/> 不同，这里只借用原版通过 <c>MTI</c>/<c>MTRX</c>/<c>PxlsLoader</c> 加载好的对象，不拥有、不释放，因此也不需要 <see cref="CLResourceFolderAttribute"/>。
    ///
    /// 字段类型决定拿到什么：
    /// <list type="bullet">
    /// <item><see cref="Pxls.GamePxlsLease"/>：借用句柄，启动时就填好；可以查 <c>IsReady</c>、取 pose/frame、<c>Release()</c>。</item>
    /// <item><c>PixelLiner.PxlCharacter</c>：原版角色对象。</item>
    /// <item><c>XX.MImage</c>：原版图像。</item>
    /// </list>
    ///
    /// 后两种在游戏资源就绪后取一次，那时原版还没加载的资源会一直是 <c>null</c>；资源会晚些加载的，用 <see cref="Pxls.GamePxlsLease"/>。
    /// </summary>
    /// <example>
    /// <code>
    /// static class VanillaPortraits
    /// {
    ///     // 借用原版诺艾尔的事件立绘；不需要 [CLResourceFolder]。
    ///     [CLGameResource("EvImg/__ev_n.pxls")]
    ///     public static CradleLoader.Res.Pxls.GamePxlsLease NoelPortrait;
    ///
    ///     [CLGameResource("MapChars/sub_a.pxls")]
    ///     public static PixelLiner.PxlCharacter AliceMapChar;
    /// }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
    public sealed class CLGameResourceAttribute : Attribute
    {
        /// <summary>声明要借用的原版资源，<paramref name="logicalPath"/> 的写法见 <see cref="LogicalPath"/>。</summary>
        public CLGameResourceAttribute(string logicalPath)
        {
            LogicalPath = logicalPath;
        }

        /// <summary>
        /// 原版 Bundle 逻辑路径 + PXLS 名，例如 <c>EvImg/__ev_n.pxls</c>。
        /// 扩展名可省略；不接受绝对路径、盘符和 <c>..</c>。
        /// </summary>
        public string LogicalPath { get; }
    }
}
