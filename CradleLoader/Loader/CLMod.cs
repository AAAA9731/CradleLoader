using BepInEx.Unity.Mono;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Loader
{
    /// <summary>
    /// 模组包里代码入口类的基类。入口类可选，一个包最多一个；不写 <c>[BepInPlugin]</c>，
    /// 预加载器按 About.xml 生成一个继承它的插件类，由 BepInEx 照常加载，所以用法和 <c>BaseUnityPlugin</c> 一样（Awake、Update、Logger、Config）。
    /// 入口类要求：public、不是 sealed、有 public 或 protected 的无参构造函数。
    /// </summary>
    public abstract class CLMod : BaseUnityPlugin
    {
        /// <summary>这个插件所属的模组包；Awake 里就能用。</summary>
        public ModPackage Package => ModPackageRegistry.Find(Info.Metadata.GUID);

        /// <summary>CradleLoader 各模块初始化、全部模组内容登记完之后调用一次；此时设置项和 <c>CLAPI.Save</c> 都已就绪。</summary>
        protected virtual void OnDataLoaded() { }

        internal void InvokeDataLoaded() => OnDataLoaded();
    }
}
