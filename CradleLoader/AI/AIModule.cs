#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CradleLoader.AI.Authoring;

namespace CradleLoader.AI;

/// <summary>AI 行为框架：内置行为树、配置目录里的行为树、NPC 提供者扫描与步进补丁。</summary>
internal static class AIModule
{
    static bool initialized;

    internal static void Initialize()
    {
        if (initialized) return;
        initialized = true;

        Assembly own = typeof(AIModule).Assembly;
        CheckBuiltIns(BehaviorRepository.LoadEmbedded(own));
        LoadTrees(TreesDirectory);
        foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies.Where(x => x != null && x != own).Distinct())
        {
            CLAPI.Errors.Guard(() => BehaviorRepository.LoadEmbedded(assembly), $"loading .cai from '{assembly.GetName().Name}'");
        }
        BehaviorRepository.CheckReferences();
        CnpcRegistry.ScanModules();
        AIActorRegistry.Initialize();
        AiFactions.Initialize();
        CLAPI.Errors.Guard(AIStepPatches.Apply, "applying AI step patches");
        CLAPI.Errors.Guard(AIReplacePatches.Apply, "applying AI replace patches");
        CLAPI.Errors.Guard(AIFactionPatches.Apply, "applying AI faction patches");
    }

    /// <summary>加载器自带的 .cai 必须与 <see cref="CaiBuiltInBehaviors.Ids"/> 一致，编辑器的下拉列的就是那份列表。</summary>
    static void CheckBuiltIns(List<string> loaded)
    {
        var expected = new HashSet<string>(CaiBuiltInBehaviors.Ids, StringComparer.Ordinal);
        var actual = new HashSet<string>(loaded, StringComparer.Ordinal);
        if (expected.SetEquals(actual)) return;
        Plugin.Logger.LogError($"[CradleLoader.AI] Built-in behavior ids do not match CaiBuiltInBehaviors.Ids. " +
            $"Loaded: [{string.Join(", ", actual)}]; declared: [{string.Join(", ", expected)}].");
    }

    /// <summary>玩家改行为树的目录（BepInEx/config/CradleLoader/AI/trees），启动时读一次，控制台 <c>ai reload</c> 再读。</summary>
    internal static string TreesDirectory => Path.Combine(CLAPI.Paths.ConfigDir, "AI", "trees");

    /// <summary>启动时把目录（含子目录）里的 .cai 各编译一次；目录不存在就建一个空的。</summary>
    static void LoadTrees(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (string path in Directory.EnumerateFiles(directory, "*.cai", SearchOption.AllDirectories))
        {
            BehaviorRepository.LoadFile(path);
        }
    }
}
