using System.IO;
using System.Reflection;
using BepInEx;
using CradleLoader.Components;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>自定义 AI 行为能力的组件入口。</summary>
public sealed class CLAIComponent : CLComponent
{
    PaiHotReload? hotReload;

    public override string Id => "CradleLoader.AI";
    public override int Order => 1000;

    public override void Awake()
    {
        AISettings.Resolve();
        BehaviorRepository.LoadEmbedded(Assembly.GetExecutingAssembly());
        string directory = Path.Combine(Paths.ConfigPath, "CradleLoader", "AI", "trees");
        hotReload = new PaiHotReload(directory);
        hotReload.Initialize();
    }

    public override void Start() => PnpcRegistry.ScanModules();

    public override void Update()
    {
        float deltaTime = Time.deltaTime;
        hotReload?.Tick(deltaTime);
        AIActorRegistry.Tick(deltaTime);
    }

    public override void Shutdown()
    {
        AIActorRegistry.Shutdown();
        PnpcRegistry.Clear();
        hotReload = null;
    }
}
