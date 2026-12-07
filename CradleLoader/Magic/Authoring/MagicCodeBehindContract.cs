using System.Text;

namespace CradleLoader.Magic.Authoring
{
    /// <summary>
    /// Signature contract of the author callback in <c>.cmagic.cs</c>, and the skeleton text written when the file is first created.
    /// CradleToolkit's code sync and generator both use the constants here, so both sides must agree. Depends only on the BCL,
    /// because CradleToolkit links this file into the VSIX build.
    /// </summary>
    public static class MagicCodeBehindContract
    {
        /// <summary>Runtime namespace; both the skeleton and the generated file have a using for it.</summary>
        public const string RuntimeNamespace = "CradleLoader.Magic.Runtime";

        /// <summary>Author callback called once per cast.</summary>
        public const string RunMethodName = "RunAsync";

        public const string ReturnTypeName = "Task";

        public const string ContextTypeName = "MagicRuntimeContext";

        public const string ContextParameterName = "context";

        public const string CancellationTypeName = "CancellationToken";

        public const string CancellationParameterName = "cancellationToken";

        /// <summary>Accessibility of the author callback. The other half of the generated partial is in the same class, so private is enough.</summary>
        public const string Accessibility = "private";

        /// <summary>Fallback namespace for generated code when there is no namespace.</summary>
        public const string FallbackNamespace = "CradleLoader.Generated";

        /// <summary>
        /// Signature shown in diagnostics. Without <c>async</c>: the signature check ignores it, so adding <c>await</c> does not change the signature.
        /// </summary>
        public static string SignatureText =>
            Accessibility + " " + ReturnTypeName + " " + RunMethodName + "(" +
            ContextTypeName + " " + ContextParameterName + ", " +
            CancellationTypeName + " " + CancellationParameterName + ")";

        /// <summary>
        /// Skeleton written when <c>.cmagic.cs</c> is first created; it never overwrites an existing file. Line endings are always CRLF, matching the generator output.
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
        /// Skeleton of the author callback: only returns <c>Task.CompletedTask</c>, no sample. No <c>async</c> (an empty body would raise CS1998);
        /// the author adds it with the first <c>await</c>.
        /// </summary>
        public static string BuildRunMethod(string indent)
        {
            var text = new StringBuilder();
            text.Append(indent).Append("/// <summary>\r\n");
            text.Append(indent).Append("/// Called once per cast. The magic runs while this Task is alive; however it exits\r\n");
            text.Append(indent).Append("/// (completion, cancellation, exception), the magic ends immediately and CradleLoader does the cleanup.\r\n");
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
