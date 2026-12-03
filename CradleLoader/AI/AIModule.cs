#nullable enable
using System.IO;
using UnityEngine;

namespace CradleLoader.AI;

/// <summary>AI 行为框架：内置行为树、配置目录里的行为树、NPC 提供者扫描与每帧推进。</summary>
internal static class AIModule
{
    static bool initialized;

    internal static void Initialize()
    {
        if (initialized) return;
        initialized = true;

        BehaviorRepository.LoadEmbedded(typeof(AIModule).Assembly);
        LoadTrees(Path.Combine(CLAPI.Paths.ConfigDir, "AI", "trees"));
        PnpcRegistry.ScanModules();
    }

    /// <summary>启动时把目录（含子目录）里的 .pai 各编译一次；目录不存在就建一个空的。</summary>
    static void LoadTrees(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (string path in Directory.EnumerateFiles(directory, "*.pai", SearchOption.AllDirectories))
        {
            BehaviorRepository.LoadFile(path);
        }
    }

    internal static void Update()
    {
        AIActorRegistry.Tick(Time.deltaTime);
    }

    internal static void Shutdown()
    {
        AIActorRegistry.Shutdown();
        PnpcRegistry.Clear();
    }
}
