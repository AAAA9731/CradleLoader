using System.Reflection;

namespace CradleLoader.Particles.Effects
{
    /// <summary>一份已经登记的内嵌 .ceffect 资源的只读信息。</summary>
    public sealed class EffectFileRecord
    {
        internal EffectFileRecord(Assembly owner, string resourceName, string virtualName, string text)
        {
            Owner = owner;
            ResourceName = resourceName;
            VirtualName = virtualName;
            Text = text;
        }

        /// <summary>内嵌这份资源的程序集，即登记它的模组。</summary>
        public Assembly Owner { get; }
        /// <summary>程序集里的内嵌资源名（manifest resource name），自动扫描到的都以 .ceffect 结尾。</summary>
        public string ResourceName { get; }
        /// <summary>文件在原版加载器里的名字，只含字母、数字、下划线。</summary>
        public string VirtualName { get; }
        /// <summary>文件文本的字符数，按 UTF-16 字符计、不是字节。</summary>
        public int CharacterCount => Text.Length;
        internal string Text { get; }
    }
}
