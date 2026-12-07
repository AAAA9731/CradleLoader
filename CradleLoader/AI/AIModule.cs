#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CradleLoader.AI.Authoring;

namespace CradleLoader.AI;

/// <summary>AI behavior framework: built-in behavior trees, behavior trees from the config folder, NPC provider scanning and step patches.</summary>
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

    /// <summary>The loader's bundled .cai files must match <see cref="CaiBuiltInBehaviors.Ids"/>; the editor's dropdown lists exactly that list.</summary>
    static void CheckBuiltIns(List<string> loaded)
    {
        var expected = new HashSet<string>(CaiBuiltInBehaviors.Ids, StringComparer.Ordinal);
        var actual = new HashSet<string>(loaded, StringComparer.Ordinal);
        if (expected.SetEquals(actual)) return;
        Plugin.Logger.LogError($"[CradleLoader.AI] Built-in behavior ids do not match CaiBuiltInBehaviors.Ids. " +
            $"Loaded: [{string.Join(", ", actual)}]; declared: [{string.Join(", ", expected)}].");
    }

    /// <summary>Folder where players edit behavior trees (BepInEx/config/CradleLoader/AI/trees); read once at startup and again on the console command <c>ai reload</c>.</summary>
    internal static string TreesDirectory => Path.Combine(CLAPI.Paths.ConfigDir, "AI", "trees");

    /// <summary>Compiles each .cai in the folder (subfolders included) once at startup; creates an empty folder if it does not exist.</summary>
    static void LoadTrees(string directory)
    {
        Directory.CreateDirectory(directory);
        foreach (string path in Directory.EnumerateFiles(directory, "*.cai", SearchOption.AllDirectories))
        {
            BehaviorRepository.LoadFile(path);
        }
    }
}
