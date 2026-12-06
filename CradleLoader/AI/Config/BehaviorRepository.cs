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
    /// <summary>正在创建根节点的行为 id，外层在前。展开 SubTree 时用来发现循环。</summary>
    static readonly List<string> Creating = new List<string>();

    /// <summary>
    /// 为 <paramref name="actor"/> 建行为实例。参数表是有效表（被引用行为的参数，父行为同名的覆盖）。
    /// 行为 id 未登记时返回 false；引用循环、引用的行为不存在等错误会报告并返回 false；覆盖的键不存在或类型不符同样返回 false。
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
    /// 读一个 .cai 并登记：同一路径上次登记的行为被替换，引用它的 SubTree 也跟着重载（启动时和控制台 <c>ai reload</c> 都走这里）。
    /// 成功返回 <c>null</c>；失败时报告错误并返回原因（编译、校验失败发生在登记之前，已登记的行为不动）。
    /// </summary>
    internal static string? LoadFile(string path)
    {
        try
        {
            CompiledBehavior compiled = BehaviorCompiler.Compile(CaiJson.Load(Path.GetFullPath(path)));
            // 先查 id 冲突再移除旧 id，否则冲突时会丢掉本文件原有的行为。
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

    /// <summary>加载程序集里嵌入的 .cai，返回登记成功的行为 id。单个资源失败只报告，不影响其它资源。</summary>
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

    /// <summary>已登记的行为 id，不论能否创建实例。</summary>
    internal static bool Contains(string behaviorId) => Behaviors.TryGet(behaviorId, out _);

    /// <summary>
    /// 全部加载完后调用一次。引用的行为不存在、或沿 SubTree 引用绕回来，都报错；每个环只报一次。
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
    /// 建 SubTree 节点展开的根节点：找到被引用的行为，用它的主树编译（节点 id 带行为 id 前缀）。
    /// </summary>
    internal static BehaviorNode CreateSubTreeRoot(string behaviorId)
        => Behaviors.TryGet(behaviorId, out CompiledBehavior behavior)
            ? behavior.CreateRoot(expanded: true)
            : throw new InvalidOperationException($"SubTree references behavior '{behaviorId}', which is not loaded.");

    /// <summary>
    /// 在创建 <paramref name="behaviorId"/> 的根节点期间执行 <paramref name="create"/>。id 已在创建栈里时抛出，消息写出整条路径。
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
    /// 有效参数表：先取被引用行为（递归）的参数，本行为同名参数覆盖。多个被引用行为声明同名参数时，先出现的为准。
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

    /// <summary>形如 "a -> b -> a"：从 <paramref name="id"/> 第一次出现的位置开始，到再次回到它为止。</summary>
    static InvalidOperationException CycleError(IReadOnlyList<string> path, string id)
    {
        int start = path.Count == 0 ? 0 : path.ToList().IndexOf(id);
        return new InvalidOperationException("SubTree reference cycle: " + string.Join(" -> ", path.Skip(start)) + " -> " + id + ".");
    }

    /// <summary>id 自己，以及直接或间接引用它的行为。它们展开的是 id 的旧版本，重载时要一起重建。</summary>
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
