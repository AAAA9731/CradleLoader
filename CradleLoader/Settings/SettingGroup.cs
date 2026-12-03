using System;
using System.Collections.Generic;
using System.IO;

namespace CradleLoader.Settings
{
    /// <summary>
    /// 一个模组的设置项集合。<see cref="ModId"/> 同时是配置文件名，
    /// <see cref="DisplayName"/> 是渲染到原版设置界面里的分区标题。
    /// </summary>
    internal sealed class SettingGroup
    {
        readonly List<SettingDefinition> settings = [];
        readonly Dictionary<string, SettingDefinition> byId = new(StringComparer.Ordinal);

        internal SettingGroup(string modId, string displayName)
        {
            if (string.IsNullOrEmpty(modId))
            {
                throw new ArgumentException("ModId cannot be empty", nameof(modId));
            }

            // ModId 会拼进文件路径，须提前拒绝非法字符。
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                if (modId.IndexOf(c) >= 0)
                {
                    throw new ArgumentException($"ModId contains the illegal file name character '{c}': {modId}", nameof(modId));
                }
            }

            ModId = modId;
            DisplayName = string.IsNullOrEmpty(displayName) ? modId : displayName;
        }

        public string ModId { get; }

        /// <summary>分区标题的原始串，可能是 <c>&amp;&amp;</c> 开头的本地化键。</summary>
        public string DisplayName { get; internal set; }

        /// <summary>按当前语言求值之后的分区标题；求值推迟到此处，理由同 <see cref="SettingDefinition"/> 的 <c>Display*</c>。</summary>
        public string DisplayTitle => CLAPI.Localization.Text(DisplayName);

        /// <summary>分区之间的排序权重，小的在前；相同则按注册先后。</summary>
        public int Order { get; internal set; }

        /// <summary>第一个声明这个分区的类所在的程序集（不为 null）；模组设置页据此把分区归到模组名下。</summary>
        internal System.Reflection.Assembly OwnerAssembly { get; set; }

        /// <summary>是否 CradleLoader 自己的分区；否则是第三方模组的。重置弹窗据此区分"加载器设置"和"模组设置"。</summary>
        internal bool IsLoaderGroup => OwnerAssembly == typeof(Plugin).Assembly;

        public IReadOnlyList<SettingDefinition> Settings => settings;

        internal void Add(SettingDefinition setting)
        {
            if (byId.ContainsKey(setting.Id))
            {
                throw new ArgumentException($"Group {ModId} already has a setting with Id {setting.Id}");
            }

            setting.Group = this;
            settings.Add(setting);
            byId[setting.Id] = setting;
        }
    }
}
