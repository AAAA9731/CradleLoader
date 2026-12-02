using CradleLoader.Components;
using CradleLoader.Magic.Game;
using CradleLoader.Magic.Runtime;

namespace CradleLoader.Magic
{
    /// <summary>
    /// 自定义魔法模块入口。
    ///
    /// 顺序有硬约束：注册（扫描提供器、分配数字 Id、登记名称）必须在 <see cref="Awake"/> 完成，
    /// 因为 <c>MKind</c> 注入和读档保护两条补丁都可能在 <see cref="Start"/> 之前就被触发，
    /// 而它们只有在注册表就绪时才有东西可注入。
    /// </summary>
    public sealed class CLMagicComponent : CLComponent
    {
        public override string Id => "CradleLoader.Magic";

        public override int Order => 500;

        public override void Awake()
        {
            MagicRuntimeHost.Initialize();
        }

        public override void Start()
        {
            // 提供器可能住在插件程序集或组件程序集里，两边都扫（去重见 ModulesAPI.ModuleAssemblies）。
            CLAPI.Errors.Guard(
                () => MagicRegistry.Discover(CLAPI.Modules.ModuleAssemblies),
                "discovering custom magic definitions");

            // MKind 表通常在这之前就加载过一次了；补丁的 Postfix 只在真正重新加载时才触发。
            CLAPI.Errors.Guard(MagicKindInjector.Inject, "injecting custom MKind entries");
        }

        public override void Update()
        {
            MagicRuntimeHost.Update();
        }

        public override void Shutdown()
        {
            MagicRuntimeHost.Shutdown();
        }
    }
}
