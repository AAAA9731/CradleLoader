using System;
using System.Collections.Generic;
using System.Linq;
using CradleLoader.Particles.Effects;

namespace CradleLoader.Particles.Debugging
{
    /// <summary>Particles 页里的一份 .ceffect：模组登记的原文加上它的语法轮廓。</summary>
    internal sealed class CEffectDebugDocument
    {
        private readonly CEffectOutline _outline;

        internal CEffectDebugDocument(string virtualName, string displayPath, string owner, string text, CEffectOutline outline)
        {
            VirtualName = virtualName;
            DisplayPath = displayPath;
            Owner = owner;
            Text = text;
            _outline = outline;
        }

        internal string VirtualName { get; }

        /// <summary>内嵌资源名，如 <c>MyMod.Effects.Sparks.ceffect</c>。</summary>
        internal string DisplayPath { get; }

        /// <summary>登记这份文件的程序集名。</summary>
        internal string Owner { get; }

        internal string Text { get; }
        internal IReadOnlyList<CEffectSection> Sections => _outline.Sections;
    }

    /// <summary>
    /// Particles 页列出的文件：内嵌 .ceffect 的登记目录（<see cref="EffectFileRegistry"/>），每份附上语法轮廓。
    /// 目录在启动时封存一次；这里按目录对象缓存，目录换了才重新解析。
    /// </summary>
    internal static class CEffectDebugCatalog
    {
        private static IReadOnlyList<EffectFileRecord> _source;
        private static IReadOnlyList<CEffectDebugDocument> _documents = Array.Empty<CEffectDebugDocument>();

        internal static IReadOnlyList<CEffectDebugDocument> Documents
        {
            get
            {
                IReadOnlyList<EffectFileRecord> files = EffectFileRegistry.Instance.Files;
                if (!object.ReferenceEquals(files, _source))
                {
                    // 封存时每份文本都解析过，这里不会抛。
                    _documents = files
                        .Select(record => new CEffectDebugDocument(
                            record.VirtualName,
                            record.ResourceName,
                            record.Owner.GetName().Name,
                            record.Text,
                            CEffectSyntax.Parse(record.Text, record.ResourceName)))
                        .ToList()
                        .AsReadOnly();
                    _source = files;
                }

                return _documents;
            }
        }
    }
}
