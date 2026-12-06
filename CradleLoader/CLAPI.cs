using CradleLoader.Title;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        /// <summary>主菜单按钮相关 API。</summary>
        public static MainMenuAPI MainMenu { get; } = new();

        /// <summary>设置项相关 API：声明的设置项会渲染进原版设置界面并自动持久化。</summary>
        public static Settings.SettingsAPI Settings { get; } = new();

        // 游戏能力层入口 CLAPI.Game 是一个嵌套静态类，定义在 Api/Game/CLGameAPI.cs；ESC 菜单的自定义分类也在那里（CLAPI.Game.Menu.AddCategory）。

        /// <summary>显示用字符串（<c>&amp;&amp;key</c>）的求值入口；查 key 时原版文本表优先，再查 CradleLoader 的文案表（内置文案与 <c>.clang</c>）。</summary>
        public static Localization.LocalizationAPI Localization { get; } = new();

        /// <summary>
        /// 模组存档数据：标了 <see cref="Save.CLSaveDataAttribute"/> 的类随原版存档一起存取，写在 <c>.aicsave</c> 原版数据之后。
        /// 请求原版自动存档是另一个入口 <see cref="Game.Save"/>。
        /// </summary>
        public static Save.SaveAPI Save { get; } = new();

        /// <summary>模组素材：按模组挂载目录，取图片、音频、视频、PXLS 等；也可以用 <see cref="Res.CLResourceAttribute"/> 让字段在启动时自动填好。</summary>
        public static Res.ResAPI Res { get; } = new();

        /// <summary>事件命令：给原版事件脚本加命令，见 <see cref="Events.EventAPI"/>；模组用 <c>[CLEventCommand]</c> 标方法也能登记。</summary>
        public static Events.EventAPI Events { get; } = new();

        /// <summary>自定义合成配方：查询配方 key、是否学会，以及让玩家学会一条配方。配方本身由 .cct 定义，见 <see cref="Crafting.CraftingAPI"/>。</summary>
        public static Crafting.CraftingAPI Crafting { get; } = new();

        // ── 以下是各处共用的基础设施。

        /// <summary>BepInEx 已加载插件的只读视图；软依赖判断走 <see cref="Loader.ModulesAPI.IsLoaded"/>。</summary>
        public static Loader.ModulesAPI Modules { get; } = new();

        /// <summary>CradleLoader 系列约定的目录结构。见 <see cref="Infra.PathsAPI"/>。</summary>
        public static Infra.PathsAPI Paths { get; } = new();

        /// <summary>类型扫描：结果按程序集缓存，程序集里有加载失败的类型时跳过它们。见 <see cref="Infra.TypesAPI"/>。</summary>
        public static Infra.TypesAPI Types { get; } = new();

        /// <summary>扩展原版写死的枚举：给模组内容分配不冲突的枚举值，并让原版的名字解析认得它们。见 <see cref="Enums.EnumsAPI"/>。</summary>
        public static Enums.EnumsAPI Enums { get; } = new();

        /// <summary>错误上报：写进日志并在标题画面告知玩家。见 <see cref="Errors.ErrorsAPI"/>。</summary>
        public static Errors.ErrorsAPI Errors { get; } = new();

        /// <summary>游戏内的模组控制台（设置里打开后按热键呼出）：打印、执行命令，用 <see cref="DevConsole.CLCommandAttribute"/> 加命令。</summary>
        public static DevConsole.DevConsoleAPI DevConsole { get; } = new();
    }
}
