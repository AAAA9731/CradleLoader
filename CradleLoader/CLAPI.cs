using CradleLoader.EscMenu;
using CradleLoader.Title;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        /// <summary>主菜单按钮相关 API。</summary>
        public static MainMenuAPI MainMenu { get; } = new();

        /// <summary>游戏内 ESC 菜单分类扩展，以及菜单本身的打开/关闭与世界暂停策略控制。</summary>
        public static GameMenuAPI GameMenu { get; } = new();

        /// <summary>设置项相关 API：声明的设置项会渲染进原版设置界面并自动持久化。</summary>
        public static Settings.SettingsAPI Settings { get; } = new();

        // 游戏能力层入口 CLAPI.Game 是一个嵌套静态类，定义在 Api/Game/CLGameAPI.cs。

        /// <summary>本地化 resolver 注册表：注册 key→文案回调，原版查表（<c>TX.getTX</c>）优先采用。</summary>
        public static Localization.LocalizationAPI Localization { get; } = new();

        // ── 以下是全库共用的基础设施，与任何单一子系统的领域无关（领域概念应去 UIAPI / ResAPI）。

        /// <summary>BepInEx 已加载插件的只读视图；软依赖判断走 <see cref="Loader.ModulesAPI.IsLoaded"/>。</summary>
        public static Loader.ModulesAPI Modules { get; } = new();

        /// <summary>CradleLoader 系列约定的目录结构。见 <see cref="Infra.PathsAPI"/>。</summary>
        public static Infra.PathsAPI Paths { get; } = new();

        /// <summary>全系列唯一的类型扫描器，带缓存与 <c>ReflectionTypeLoadException</c> 兜底。</summary>
        public static Infra.TypesAPI Types { get; } = new();

        /// <summary>扩展原版写死的枚举：给模组内容分配不冲突的枚举值，并让原版的名字解析认得它们。见 <see cref="Enums.EnumsAPI"/>。</summary>
        public static Enums.EnumsAPI Enums { get; } = new();

        /// <summary>错误上报：按堆栈找出是哪个模组出的错，写进日志并在标题画面告知玩家。见 <see cref="Errors.ErrorsAPI"/>。</summary>
        public static Errors.ErrorsAPI Errors { get; } = new();
    }
}
