namespace CradleLoader.Localization
{
    /// <summary>
    /// 由 <c>.clang</c> 生成的注册类实现：把这份文件里的 Key/文案交给
    /// <see cref="ClangRuntime.Register"/>。见 <see cref="ClangAutoRegistrationAttribute"/>。
    /// </summary>
    public interface IClangRegistrar
    {
        /// <summary>把这份 <c>.clang</c> 的全部文案登记进文案表。</summary>
        void Register();
    }
}
