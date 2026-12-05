using System.Text;

namespace CradleLoader.Magic.Authoring
{
    /// <summary>
    /// <c>.cmagic.cs</c> 里作者回调的签名契约，以及首次创建时写入的骨架文本。
    /// CradleToolkit 的代码同步和生成器都引用这里的常量，两边必须一致。只依赖 BCL，
    /// 因为 CradleToolkit 会把这个文件链接进 VSIX 编译。
    /// </summary>
    public static class MagicCodeBehindContract
    {
        /// <summary>运行时命名空间；骨架和生成文件都 using 它。</summary>
        public const string RuntimeNamespace = "CradleLoader.Magic.Runtime";

        /// <summary>一次施法只调用一次的作者回调。</summary>
        public const string RunMethodName = "RunAsync";

        public const string ReturnTypeName = "Task";

        public const string ContextTypeName = "MagicRuntimeContext";

        public const string ContextParameterName = "context";

        public const string CancellationTypeName = "CancellationToken";

        public const string CancellationParameterName = "cancellationToken";

        /// <summary>作者回调的可见性。生成的 partial 另一半在同一个类里，因此 private 就够。</summary>
        public const string Accessibility = "private";

        /// <summary>无命名空间时生成代码落到的兜底命名空间。</summary>
        public const string FallbackNamespace = "CradleLoader.Generated";

        /// <summary>
        /// 诊断文本里显示的签名。不含 <c>async</c>：签名检查不看它，作者写上 <c>await</c> 后签名不变。
        /// </summary>
        public static string SignatureText =>
            Accessibility + " " + ReturnTypeName + " " + RunMethodName + "(" +
            ContextTypeName + " " + ContextParameterName + ", " +
            CancellationTypeName + " " + CancellationParameterName + ")";

        /// <summary>
        /// 首次创建 <c>.cmagic.cs</c> 时写入的骨架，文件已存在时不用它覆盖。换行固定 CRLF，与生成器输出一致。
        /// </summary>
        public static string BuildSkeleton(string namespaceName, string className)
        {
            var text = new StringBuilder();
            text.Append("using System.Threading;\r\n");
            text.Append("using System.Threading.Tasks;\r\n");
            text.Append("using ").Append(RuntimeNamespace).Append(";\r\n");
            text.Append("\r\n");
            text.Append("namespace ").Append(namespaceName).Append("\r\n");
            text.Append("{\r\n");
            text.Append("    public sealed partial class ").Append(className).Append("\r\n");
            text.Append("    {\r\n");
            text.Append(BuildRunMethod("        "));
            text.Append("    }\r\n");
            text.Append("}\r\n");
            return text.ToString();
        }

        /// <summary>
        /// 作者回调的骨架：只返回 <c>Task.CompletedTask</c>，不带示例。不写 <c>async</c>（空方法体会报 CS1998），
        /// 作者写下第一个 <c>await</c> 时再补上。
        /// </summary>
        public static string BuildRunMethod(string indent)
        {
            var text = new StringBuilder();
            text.Append(indent).Append("/// <summary>\r\n");
            text.Append(indent).Append("/// 一次施法只调用一次。这个 Task 存活期间魔法就在运行；它不管以什么方式退出\r\n");
            text.Append(indent).Append("/// （正常完成、取消、抛异常）都代表魔法立即结束，收尾由 CradleLoader.Magic 负责。\r\n");
            text.Append(indent).Append("/// </summary>\r\n");
            text.Append(indent).Append(Accessibility).Append(" ").Append(ReturnTypeName).Append(" ")
                .Append(RunMethodName).Append("(\r\n");
            text.Append(indent).Append("    ").Append(ContextTypeName).Append(" ").Append(ContextParameterName).Append(",\r\n");
            text.Append(indent).Append("    ").Append(CancellationTypeName).Append(" ").Append(CancellationParameterName).Append(")\r\n");
            text.Append(indent).Append("{\r\n");
            text.Append(indent).Append("    return ").Append(ReturnTypeName).Append(".CompletedTask;\r\n");
            text.Append(indent).Append("}\r\n");
            return text.ToString();
        }
    }
}
