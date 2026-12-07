#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CradleLoader.AI.Authoring;
using CradleLoader.Content;

namespace CradleLoader.AI;

internal static class BehaviorRepository
{
    static readonly ContentCatalog<string, CompiledBehavior> Behaviors =
        new ContentCatalog<string, CompiledBehavior>(StringComparer.Ordinal, ContentConflictPolicy.ThrowImmediately);
    static readonly Dictionary<string, string> SourceIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    /// <summary>Behavior ids whose root nodes are being created, outermost first. Used to detect loops when expanding SubTrees.</summary>
    static readonly List<string> Creating = new List<string>();

    /// <summary>
    /// Builds a behavior instance for <paramref name="actor"/>. The parameter table is the effective one (referenced behaviors' parameters, overridden by same-named ones of the parent).
    /// Returns false if the behavior id is not registered; errors such as reference loops or missing referenced behaviors are reported and return false; an override with a missing key or wrong type also returns false.
    /// </summary>
    internal static bool TryCreate(string behaviorId, AIActor actor, IReadOnlyDictionary<string, object?>? overrides, out BehaviorRuntime? runtime)
    {
        runtime = null;
        try
        {
            if (!Behaviors.TryGet(behaviorId, out CompiledBehavior behavior)) return false;
            (Dictionary<string, object?> defaults, Dictionary<string, string> types) = ResolveParameters(behavior);
            var parameters = new Dictionary<string, object?>(defaults, StringComparer.Ordinal);
            if (overrides != null)
            {
                foreach (KeyValuePair<string, object?> pair in overrides)
                {
                    if (string.IsNullOrWhiteSpace(pair.Key) || !types.TryGetValue(pair.Key, out string type) ||
                        !BehaviorValues.Matches(type, pair.Value)) return false;
                    parameters[pair.Key] = pair.Value;
                }
            }
            runtime = new BehaviorRuntime(behavior, actor, parameters, types, defaults);
            return true;
        }
        catch (Exception ex)
        {
            runtime = null;
            CLAPI.Errors.Report(ex, $"Creating behavior '{behaviorId}'");
            return false;
        }
    }

    /// <summary>
    /// Reads a .cai and registers it: the behavior last registered from the same path is replaced, and SubTrees referencing it are reloaded too (both startup and the console command <c>ai reload</c> go through here).
    /// Returns <c>null</c> on success; on failure reports the error and returns the reason (compile and validation failures happen before registration, so registered behaviors stay as they are).
    /// </summary>
    internal static string? LoadFile(string path)
    {
        try
        {
            CompiledBehavior compiled = BehaviorCompiler.Compile(CaiJson.Load(Path.GetFullPath(path)));
            // Check id conflicts before removing old ids; otherwise a conflict would drop this file's existing behaviors.
            if (IsOwnedByAnotherFile(compiled.Id, path))
                throw new InvalidOperationException($"Behavior id '{compiled.Id}' is already defined by another file in this layer.");
            if (SourceIds.TryGetValue(path, out string oldId) && oldId != compiled.Id) Behaviors.Remove(oldId);
            Behaviors.TryRegister(compiled.Id, compiled, path);
            SourceIds[path] = compiled.Id;
            foreach (string id in DependentsOf(compiled.Id)) AIActorRegistry.ReloadBehavior(id);
            return null;
        }
        catch (Exception ex)
        {
            CLAPI.Errors.Report(ex, $"Loading .cai '{path}'");
            return ex.Message;
        }
    }

    static bool IsOwnedByAnotherFile(string behaviorId, string path)
        => SourceIds.Any(x => x.Value == behaviorId && !string.Equals(x.Key, path, StringComparison.OrdinalIgnoreCase));

    /// <summary>Loads .cai files embedded in the assembly and returns the behavior ids registered. A failing resource is only reported and does not affect the others.</summary>
    internal static List<string> LoadEmbedded(Assembly assembly)
    {
        var loaded = new List<string>();
        foreach (string name in assembly.GetManifestResourceNames().Where(x => x.EndsWith(".cai", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                using Stream? stream = assembly.GetManifestResourceStream(name);
                if (stream == null) continue;
                using var reader = new StreamReader(stream);
                CompiledBehavior behavior = BehaviorCompiler.Compile(CaiJson.Parse(reader.ReadToEnd()));
                Behaviors.TryRegister(behavior.Id, behavior, assembly.FullName,
                    message => CLAPI.Errors.Report(new InvalidOperationException(message), $"Loading embedded .cai '{name}'"));
                loaded.Add(behavior.Id);
            }
            catch (Exception ex) { CLAPI.Errors.Report(ex, $"Loading embedded .cai '{name}'"); }
        }
        return loaded;
    }

    /// <summary>Registered behavior ids, whether or not instances can be created.</summary>
    internal static bool Contains(string behaviorId) => Behaviors.TryGet(behaviorId, out _);

    /// <summary>
    /// Called once after everything is loaded. Missing referenced behaviors and SubTree references that loop back are errors; each cycle is reported once.
    /// </summary>
    internal static void CheckReferences()
    {
        var reportedCycles = new HashSet<string>(StringComparer.Ordinal);
        foreach (CompiledBehavior behavior in Behaviors.Snapshot.Values)
        {
            foreach (string target in behavior.References)
            {
                if (!Behaviors.TryGet(target, out _))
                {
                    ReportReference($"Behavior '{behavior.Id}' references behavior '{target}', which is not loaded.");
                    continue;
                }
                IReadOnlyList<string>? loop = CaiValidator.FindLoopBack(target, behavior.Id, id => ReferencesOf(id));
                if (loop == null) continue;
                string key = string.Join(",", loop.Distinct().OrderBy(x => x, StringComparer.Ordinal));
                if (reportedCycles.Add(key))
                    ReportReference($"SubTree reference cycle: {behavior.Id} -> {string.Join(" -> ", loop)}.");
            }
        }
    }

    static void ReportReference(string message) => CLAPI.Errors.Report(new InvalidOperationException(message), "Checking AI behavior references");

    static IReadOnlyList<string>? ReferencesOf(string behaviorId)
        => Behaviors.TryGet(behaviorId, out CompiledBehavior behavior) ? behavior.References : null;

    /// <summary>
    /// Builds the root node a SubTree node expands to: finds the referenced behavior and compiles its main tree (node ids get the behavior id prefix).
    /// </summary>
    internal static BehaviorNode CreateSubTreeRoot(string behaviorId)
        => Behaviors.TryGet(behaviorId, out CompiledBehavior behavior)
            ? behavior.CreateRoot(expanded: true)
            : throw new InvalidOperationException($"SubTree references behavior '{behaviorId}', which is not loaded.");

    /// <summary>
    /// Runs <paramref name="create"/> while creating the root node of <paramref name="behaviorId"/>. Throws if the id is already on the creation stack, with the full path in the message.
    /// </summary>
    internal static BehaviorNode WithCreating(string behaviorId, Func<BehaviorNode> create)
    {
        if (Creating.Contains(behaviorId)) throw CycleError(Creating, behaviorId);
        Creating.Add(behaviorId);
        try
        {
            return create();
        }
        finally
        {
            Creating.RemoveAt(Creating.Count - 1);
        }
    }

    /// <summary>
    /// Effective parameter table: parameters of referenced behaviors (recursively) first, overridden by same-named ones of this behavior. When several referenced behaviors declare the same name, the first one wins.
    /// </summary>
    static (Dictionary<string, object?> Defaults, Dictionary<string, string> Types) ResolveParameters(CompiledBehavior behavior)
    {
        Dictionary<string, (string Type, object? Default)> merged = CollectParameters(behavior, new List<string>());
        return (merged.ToDictionary(x => x.Key, x => x.Value.Default, StringComparer.Ordinal),
            merged.ToDictionary(x => x.Key, x => x.Value.Type, StringComparer.Ordinal));
    }

    static Dictionary<string, (string Type, object? Default)> CollectParameters(CompiledBehavior behavior, List<string> path)
    {
        if (path.Contains(behavior.Id)) throw CycleError(path, behavior.Id);
        path.Add(behavior.Id);
        var result = new Dictionary<string, (string Type, object? Default)>(StringComparer.Ordinal);
        foreach (string reference in behavior.References)
        {
            if (!Behaviors.TryGet(reference, out CompiledBehavior target))
                throw new InvalidOperationException($"SubTree in '{behavior.Id}' references behavior '{reference}', which is not loaded.");
            foreach (KeyValuePair<string, (string Type, object? Default)> pair in CollectParameters(target, path))
                if (!result.ContainsKey(pair.Key)) result.Add(pair.Key, pair.Value);
        }
        path.RemoveAt(path.Count - 1);
        foreach (string key in behavior.ParameterTypes.Keys)
            result[key] = (behavior.ParameterTypes[key], behavior.Defaults[key]);
        return result;
    }

    /// <summary>Of the form "a -> b -> a": from the first occurrence of <paramref name="id"/> until it comes back.</summary>
    static InvalidOperationException CycleError(IReadOnlyList<string> path, string id)
    {
        int start = path.Count == 0 ? 0 : path.ToList().IndexOf(id);
        return new InvalidOperationException("SubTree reference cycle: " + string.Join(" -> ", path.Skip(start)) + " -> " + id + ".");
    }

    /// <summary>The id itself and the behaviors that reference it directly or indirectly. They expand the old version of id and must be rebuilt together on reload.</summary>
    static List<string> DependentsOf(string id)
    {
        var result = new List<string> { id };
        bool added = true;
        while (added)
        {
            added = false;
            foreach (KeyValuePair<string, CompiledBehavior> pair in Behaviors.Snapshot)
            {
                if (result.Contains(pair.Key) || !pair.Value.References.Any(x => result.Contains(x))) continue;
                result.Add(pair.Key);
                added = true;
            }
        }
        return result;
    }
}
