#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using CradleLoader.Events;
using evt;
using m2d;

namespace CradleLoader.Map.Scripts
{
    /// <summary>
    /// 地图事件的登记表。扫描 <see cref="CLMapEventAttribute"/>，保存 <see cref="MapScripts.On"/> 的登记，
    /// 为每张地图生成脚本，并执行内部事件命令 <c>CL_MAP_EVENT</c>。
    /// </summary>
    internal static class MapScriptRegistry
    {
        const string Tag = "[CradleLoader.Map]";
        const string Source = "CradleLoader.Map";

        /// <summary>生成脚本里调用的事件命令名。参数是 <see cref="MapEventBinding.Id"/>。</summary>
        internal const string CommandName = "CL_MAP_EVENT";

        static readonly List<MapEventBinding> bindings = new List<MapEventBinding>();
        static int nextId = 1;
        static bool initialized;

        /// <summary>登记内部事件命令，并扫描插件程序集里的 <see cref="CLMapEventAttribute"/>。只执行一次。</summary>
        internal static void Initialize()
        {
            if (initialized) return;
            initialized = true;
            CLAPI.Game.Callbacks.MapActionInitialized += (_, e) => CLAPI.Errors.Guard(() => CheckOpenedMap(e.Map), "CradleLoader.Map event label point check");

            EventCommandRegistry.Add(CommandName, RunBinding, Source, Source);
            ScanAll();
            Plugin.Logger.LogInfo($"{Tag} Registered {bindings.Count} map event(s) from attributes.");
        }

        /// <summary>检查登记参数，合法返回 null，否则返回原因。<paramref name="lpKey"/> 为 null 或空串表示没有标记点。</summary>
        internal static string? Validate(string mapKey, MapEventTrigger trigger, string? lpKey)
        {
            if (string.IsNullOrWhiteSpace(mapKey)) return "the map key is empty.";
            if (!Enum.IsDefined(typeof(MapEventTrigger), trigger)) return $"'{trigger}' is not a MapEventTrigger value.";

            bool hasLp = !string.IsNullOrEmpty(lpKey);
            if (trigger == MapEventTrigger.Enter && hasLp) return "Enter events take no lpKey.";
            if (trigger != MapEventTrigger.Enter && !hasLp) return trigger + " events need a lpKey.";
            return null;
        }

        internal static MapEventBinding Add(string mapKey, MapEventTrigger trigger, string? lpKey, string? checkDescription, string owner, Action<MapEventContext> handler)
        {
            var binding = new MapEventBinding(
                nextId++,
                mapKey,
                trigger,
                string.IsNullOrEmpty(lpKey) ? null : lpKey,
                string.IsNullOrEmpty(checkDescription) ? null : checkDescription,
                owner,
                handler);
            bindings.Add(binding);
            MapScriptRevision.Bump();
            return binding;
        }

        internal static void Remove(MapEventBinding binding)
        {
            if (bindings.Remove(binding))
            {
                MapScriptRevision.Bump();
            }
        }

        internal static IReadOnlyList<MapEventBinding> Snapshot() => bindings.ToArray();

        /// <summary>
        /// 生成地图 <paramref name="map"/> 的脚本，没有登记返回 null。每个登记一个事件块，块名 <c>CL_MAP_EVENT_&lt;id&gt;</c>。
        /// 原版 Map2d.open 在建图层之前读脚本，所以这里不查标记点；找不到的标记点由 <see cref="CheckOpenedMap"/> 在进图后核对。
        /// </summary>
        internal static string? BuildScript(Map2d map)
        {
            string mapKey = map.key;
            MapEventBinding[] mine = bindings.Where(b => b.MapKey == mapKey).ToArray();
            if (mine.Length == 0) return null;

            var sb = new StringBuilder();
            sb.Append("%DEFINE_ON_POINT\n");
            foreach (MapEventBinding binding in mine)
            {
                string block = "CL_MAP_EVENT_" + binding.Id.ToString(CultureInfo.InvariantCulture);
                string call = CommandName + " " + binding.Id.ToString(CultureInfo.InvariantCulture);

                if (binding.Trigger == MapEventTrigger.Enter)
                {
                    sb.Append("/* ___ ").Append(block).Append(" ___ */\n");
                    sb.Append("load = {\n").Append(call).Append("\n}\n");
                    continue;
                }

                sb.Append("%DEFINE_ON_POINT ").Append(binding.LpKey).Append('\n');
                sb.Append("/* ___ ").Append(block).Append(" ___ */\n");
                bool check = binding.Trigger == MapEventTrigger.Check;
                sb.Append(check ? "check" : "stand").Append(" = {\n").Append(call).Append("\n}\n");
                if (check && binding.CheckDescription != null)
                {
                    sb.Append("%CHECK_DESC ").Append(binding.CheckDescription).Append('\n');
                }
                sb.Append("%DEFINE_ON_POINT\n");
            }

            string script = sb.ToString();
            Plugin.Logger.LogDebug($"{Tag} Map events for '{mapKey}':\n{script}");
            return script;
        }

        /// <summary>
        /// 进图后（图层已建）核对本图各登记的标记点：找不到时记 <see cref="MapEventBinding.LastError"/>、写警告，并删掉这条登记在图上建出的事件；
        /// 找到时清掉旧错误，LastError 只反映最近一次进图。
        /// </summary>
        internal static void CheckOpenedMap(Map2d? map)
        {
            if (map == null || map.closed) return;
            string mapKey = map.key;
            foreach (MapEventBinding binding in bindings.Where(b => b.MapKey == mapKey && b.Trigger != MapEventTrigger.Enter).ToArray())
            {
                // 用和原版 %DEFINE_ON_POINT 一样的解析（getPoint），检查结果才和实际绑定一致；
                // getLabelPoint 按 ".." 拆分层名，会把原版认不出的写法也放过去。
                if (map.getPoint(binding.LpKey, no_error: true) != null)
                {
                    binding.LastError = null;
                    continue;
                }

                string hint = binding.LpKey != null && binding.LpKey.Contains("..") ? " The layer name before '..' may only contain letters, digits and '_'." : "";
                binding.LastError = "label point '" + binding.LpKey + "' is not found in map '" + mapKey + "'." + hint;
                Plugin.Logger.LogWarning($"{Tag} {binding.Owner}: {binding.Trigger} event skipped. {binding.LastError}");
                M2EventContainer events = map.getEventContainer();
                M2EventItem? item = events?.Get("CL_MAP_EVENT_" + binding.Id.ToString(CultureInfo.InvariantCulture), no_make: true, no_error: true);
                if (item != null)
                {
                    // remove 只把它从容器的表里拿掉，事件对象本身还在图上，要再 destruct。
                    events!.remove(item);
                    item.destruct();
                }
            }
        }

        static void ScanAll()
        {
            foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies)
            {
                string owner = Loader.ModulesAPI.ModNameOf(assembly) ?? assembly.GetName().Name;
                foreach (Type type in CLAPI.Types.Of(assembly))
                {
                    MethodInfo[] methods;
                    try
                    {
                        methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    }
                    catch (Exception ex)
                    {
                        Plugin.Logger.LogWarning($"{Tag} Could not read methods of {type.FullName}: {ex.Message}");
                        continue;
                    }

                    foreach (MethodInfo method in methods)
                    {
                        foreach (CLMapEventAttribute attribute in method.GetCustomAttributes<CLMapEventAttribute>(false))
                        {
                            RegisterAttributed(method, attribute, owner);
                        }
                    }
                }
            }
        }

        static void RegisterAttributed(MethodInfo method, CLMapEventAttribute attribute, string owner)
        {
            string who = "[CLMapEvent] " + method.DeclaringType?.FullName + "." + method.Name;
            if (!method.IsPublic || !method.IsStatic)
            {
                Errors.ErrorLog.ReportContent(owner, $"{Tag} {who} is rejected: the method must be public static.");
                return;
            }

            ParameterInfo[] parameters = method.GetParameters();
            if (method.ReturnType != typeof(void) || method.ContainsGenericParameters
                || parameters.Length != 1 || parameters[0].ParameterType != typeof(MapEventContext))
            {
                Errors.ErrorLog.ReportContent(owner, $"{Tag} {who} is rejected: the signature must be 'public static void {method.Name}(MapEventContext e)'.");
                return;
            }

            string? error = Validate(attribute.MapKey, attribute.Trigger, attribute.LpKey);
            if (error != null)
            {
                Errors.ErrorLog.ReportContent(owner, $"{Tag} {who} is rejected: {error}");
                return;
            }

            Action<MapEventContext> handler;
            try
            {
                handler = (Action<MapEventContext>)Delegate.CreateDelegate(typeof(Action<MapEventContext>), method);
            }
            catch (Exception ex)
            {
                CLAPI.Errors.Report(ex, $"binding map event method {method.DeclaringType?.FullName}.{method.Name} from {owner}");
                return;
            }

            Add(attribute.MapKey, attribute.Trigger, attribute.LpKey, attribute.CheckDescription, owner, handler);
        }

        /// <summary>
        /// <c>CL_MAP_EVENT &lt;id&gt;</c> 的处理器。运行登记的处理器，把 <see cref="MapEventContext.Run"/> 的文本包成 <c>%CL_MAP_EVENT_&lt;id&gt;</c>，
        /// 插到 EV 队列最前面。处理器抛异常时不执行已追加的文本；登记已撤销时什么也不做。
        /// </summary>
        static EventCommandResult RunBinding(string[] args)
        {
            if (args.Length == 0 || !int.TryParse(args[0], NumberStyles.None, CultureInfo.InvariantCulture, out int id))
            {
                Plugin.Logger.LogError($"{Tag} {CommandName} needs a binding id, got [{string.Join(", ", args)}].");
                return EventCommandResult.Error;
            }

            MapEventBinding? binding = bindings.Find(b => b.Id == id);
            if (binding == null) return EventCommandResult.Done;

            Map2d? map = M2DBase.Instance?.getMapObject().Get(binding.MapKey);
            var context = new MapEventContext(binding.MapKey, binding.Trigger, binding.LpKey, map);
            bool ok = true;
            binding.HitCount++;
            try
            {
                binding.Handler(context);
                binding.LastError = null;
            }
            catch (Exception ex)
            {
                ok = false;
                binding.LastError = ex.GetType().Name + ": " + ex.Message;
                CLAPI.Errors.Report(ex, $"CradleLoader.Map event of {binding.Owner} on '{binding.MapKey}'");
            }

            string script = context.Finish();
            if (!ok || script.Length == 0) return EventCommandResult.Done;

            try
            {
                var reader = new EvReader("%CL_MAP_EVENT_" + id.ToString(CultureInfo.InvariantCulture));
                reader.parseText(script);
                EV.stackReader(reader, 0);
            }
            catch (Exception ex)
            {
                binding.LastError = ex.GetType().Name + ": " + ex.Message;
                CLAPI.Errors.Report(ex, $"CradleLoader.Map event script of {binding.Owner} on '{binding.MapKey}'");
            }
            return EventCommandResult.Done;
        }
    }
}
