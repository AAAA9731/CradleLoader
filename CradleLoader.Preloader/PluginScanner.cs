using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CradleLoader.Loader.Packages;
using Mono.Cecil;

namespace CradleLoader.Preloader
{
    /// <summary>
    /// 普通 BepInEx 插件的启停与扫描，在 BepInEx 加载插件之前运行（由 <see cref="ModInstaller.Run"/> 调用）。
    /// 先执行 CradleLoader 本体留下的启停请求（<see cref="PluginToggleFile"/>：<c>X.dll</c> 和 <c>X.dll.disabled</c> 互相改名），
    /// 再扫描插件目录，结果写进状态文件，模组管理页据此列出插件。
    /// </summary>
    internal static class PluginScanner
    {
        const string BepInPluginAttribute = "BepInEx.BepInPlugin";
        const string BepInDependencyAttribute = "BepInEx.BepInDependency";
        const string StringTypeName = "System.String";
        const string ObjectTypeName = "System.Object";

        /// <summary><c>BepInEx.DependencyFlags.SoftDependency</c>。</summary>
        const int SoftDependencyFlag = 2;

        /// <summary>沿基类链找依赖的层数上限，防止程序集里出现环或异常长的继承链。</summary>
        const int MaxBaseDepth = 64;

        /// <summary>
        /// 执行请求（执行完删掉请求文件），再扫描 <paramref name="pluginsDir"/> 下所有子目录里的 <c>*.dll</c> 和 <c>*.dll.disabled</c>，
        /// 跳过 <paramref name="excludedDir"/>（模组包生成的插件）和 CradleLoader 自己（插件 GUID 为 <see cref="ModLayout.LoaderGuid"/> 的 dll）。
        /// 不抛异常：执行或读取失败的记进对应记录的 <see cref="PluginFileRecord.Problem"/>，别的交给 <paramref name="log"/>。
        /// </summary>
        /// <param name="pluginsDir">BepInEx 的插件目录（<c>BepInEx/plugins</c>）。</param>
        /// <param name="requestFile">启停请求文件（<see cref="ModLayout.PluginTogglesFile"/>）。</param>
        /// <param name="excludedDir">不扫描的目录（<see cref="ModLayout.ModPluginsDir"/>）。</param>
        /// <param name="resolverDirectories">Cecil 读特性参数里的枚举时找程序集的目录（BepInEx/core、游戏的 Managed）。</param>
        /// <param name="log">警告输出。</param>
        /// <returns>插件 dll 的记录，按相对路径排序（不区分大小写）。</returns>
        internal static List<PluginFileRecord> Run(string pluginsDir, string requestFile, string excludedDir,
            IEnumerable<string> resolverDirectories, Action<string> log)
        {
            var records = new List<PluginFileRecord>();
            try
            {
                Dictionary<string, string> problems = ApplyRequests(pluginsDir, requestFile, excludedDir, log);
                if (Directory.Exists(pluginsDir))
                {
                    Scan(pluginsDir, excludedDir, resolverDirectories, problems, log, records);
                }

                foreach (KeyValuePair<string, string> unmatched in problems)
                {
                    log($"No plugin file was found for the toggle request {unmatched.Key}: {unmatched.Value}");
                }
            }
            catch (Exception ex)
            {
                log($"Could not scan the BepInEx plugins: {ex.Message}");
            }

            records.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.RelativePath, b.RelativePath));
            return records;
        }

        /// <summary>
        /// 执行启停请求，删掉请求文件。执行失败的原因按相对路径返回，扫描时记进对应的记录。
        /// </summary>
        static Dictionary<string, string> ApplyRequests(string pluginsDir, string requestFile, string excludedDir, Action<string> log)
        {
            var problems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, bool> requests;
            try
            {
                requests = PluginToggleFile.Read(requestFile);
            }
            catch (Exception ex)
            {
                log($"Could not read the plugin toggle requests {requestFile}: {ex.Message}");
                requests = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            }

            foreach (KeyValuePair<string, bool> request in requests)
            {
                string rel = request.Key;
                if (!IsValidRelativePath(rel))
                {
                    log($"Ignored the plugin toggle request with an invalid path: {rel}");
                    continue;
                }

                string enabledPath = Path.Combine(pluginsDir, rel.Replace('/', Path.DirectorySeparatorChar));
                string disabledPath = enabledPath + ModLayout.DisabledSuffix;
                if (ModLayout.IsUnder(enabledPath, excludedDir))
                {
                    log($"Ignored the plugin toggle request for {rel}: it belongs to a mod package.");
                    continue;
                }

                Toggle(rel, enabledPath, disabledPath, request.Value, problems, log);
            }

            if (File.Exists(requestFile))
            {
                try
                {
                    File.Delete(requestFile);
                }
                catch (Exception ex)
                {
                    log($"Could not delete the plugin toggle requests {requestFile}: {ex.Message}");
                }
            }

            return problems;
        }

        /// <summary>
        /// 按请求把 <c>X.dll</c>（<paramref name="enabledPath"/>）和 <c>X.dll.disabled</c>（<paramref name="disabledPath"/>）互相改名。
        /// 已经是要的状态时什么都不做；禁用时两个都在就不覆盖，原因记进 <paramref name="problems"/>。
        /// </summary>
        static void Toggle(string rel, string enabledPath, string disabledPath, bool enabled,
            Dictionary<string, string> problems, Action<string> log)
        {
            try
            {
                if (enabled)
                {
                    if (!File.Exists(enabledPath))
                    {
                        if (File.Exists(disabledPath))
                        {
                            File.Move(disabledPath, enabledPath);
                        }
                        else
                        {
                            log($"Could not enable {rel}: the file was not found.");
                        }
                    }
                }
                else if (File.Exists(enabledPath))
                {
                    if (File.Exists(disabledPath))
                    {
                        problems[rel] = $"Could not disable it: {Path.GetFileName(disabledPath)} already exists.";
                    }
                    else
                    {
                        File.Move(enabledPath, disabledPath);
                    }
                }
                else if (!File.Exists(disabledPath))
                {
                    log($"Could not disable {rel}: the file was not found.");
                }
            }
            catch (Exception ex)
            {
                string verb = enabled ? "enable" : "disable";
                problems[rel] = $"Could not {verb} it: {ex.Message}";
                log($"Could not {verb} {rel}: {ex.Message}");
            }
        }

        /// <summary>请求里的路径必须是插件目录之下的 <c>.dll</c> 相对路径，不能跳出去。</summary>
        static bool IsValidRelativePath(string rel)
        {
            if (string.IsNullOrEmpty(rel) || rel.IndexOf(':') >= 0 || rel[0] == '/' || rel[0] == '\\')
            {
                return false;
            }

            return rel.EndsWith(ModLayout.DllSuffix, StringComparison.OrdinalIgnoreCase)
                && !rel.Split('/', '\\').Any(segment => segment == "..");
        }

        static bool IsPluginFileName(string name)
            => name.EndsWith(ModLayout.DllSuffix, StringComparison.OrdinalIgnoreCase)
               || name.EndsWith(ModLayout.DllSuffix + ModLayout.DisabledSuffix, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// 扫描插件目录，把要列出的 dll 记进 <paramref name="records"/>；用掉的 <paramref name="problems"/> 项会被移除。
        /// </summary>
        static void Scan(string pluginsDir, string excludedDir, IEnumerable<string> resolverDirectories,
            Dictionary<string, string> problems, Action<string> log, List<PluginFileRecord> records)
        {
            string root = Path.GetFullPath(pluginsDir).TrimEnd('\\', '/');
            List<string> files = Directory.GetFiles(pluginsDir, "*", SearchOption.AllDirectories)
                .Where(f => IsPluginFileName(Path.GetFileName(f)))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();

            using (var resolver = new DefaultAssemblyResolver())
            {
                foreach (string directory in resolverDirectories)
                {
                    if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                    {
                        resolver.AddSearchDirectory(directory);
                    }
                }

                foreach (string file in files)
                {
                    if (ModLayout.IsUnder(file, excludedDir))
                    {
                        continue;
                    }

                    bool enabled = !file.EndsWith(ModLayout.DisabledSuffix, StringComparison.OrdinalIgnoreCase);
                    string enabledPath = enabled ? file : ModLayout.StripSuffix(file, ModLayout.DisabledSuffix);
                    if (!enabled && File.Exists(enabledPath))
                    {
                        log($"Skipped {Path.GetFileName(file)}: {Path.GetFileName(enabledPath)} exists as well.");
                        continue;
                    }

                    string rel = Path.GetFullPath(enabledPath).Substring(root.Length + 1).Replace('\\', '/');

                    List<PluginRecord> plugins;
                    string readProblem = null;
                    try
                    {
                        plugins = ReadPlugins(file, resolver);
                    }
                    catch (BadImageFormatException)
                    {
                        // 本地的非 .NET 文件不是插件；禁用的照样列出来，玩家才能重新启用。
                        if (enabled)
                        {
                            continue;
                        }

                        plugins = new List<PluginRecord>();
                        readProblem = "Could not read the file: it is not a .NET assembly.";
                    }
                    catch (Exception ex)
                    {
                        if (enabled)
                        {
                            log($"Could not read the plugin {rel}, skipped it: {ex.Message}");
                            continue;
                        }

                        plugins = new List<PluginRecord>();
                        readProblem = "Could not read the plugin information: " + ex.Message;
                    }

                    // 没有 [BepInPlugin] 的是库 dll，不列出。
                    if (readProblem == null && plugins.Count == 0)
                    {
                        continue;
                    }

                    // CradleLoader 自己不列出。
                    if (plugins.Any(p => string.Equals(p.Guid, ModLayout.LoaderGuid, StringComparison.Ordinal)))
                    {
                        continue;
                    }

                    var record = new PluginFileRecord { RelativePath = rel, Enabled = enabled, Problem = readProblem };
                    record.Plugins.AddRange(plugins);
                    if (problems.TryGetValue(rel, out string toggleProblem))
                    {
                        problems.Remove(rel);
                        record.Problem = record.Problem == null ? toggleProblem : record.Problem + " " + toggleProblem;
                    }

                    records.Add(record);
                }
            }
        }

        /// <summary>读程序集顶层类型上的 <c>[BepInPlugin]</c>（和 BepInEx 一样不看嵌套类型）；没有就返回空表。</summary>
        static List<PluginRecord> ReadPlugins(string file, IAssemblyResolver resolver)
        {
            var plugins = new List<PluginRecord>();
            var parameters = new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false, InMemory = true };
            using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(file, parameters))
            {
                foreach (TypeDefinition type in assembly.MainModule.Types)
                {
                    CustomAttribute pluginAttribute = type.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == BepInPluginAttribute);
                    if (pluginAttribute != null)
                    {
                        plugins.Add(ReadPlugin(type, pluginAttribute));
                    }
                }
            }

            return plugins;
        }

        static PluginRecord ReadPlugin(TypeDefinition type, CustomAttribute pluginAttribute)
        {
            var plugin = new PluginRecord
            {
                Guid = Argument(pluginAttribute, 0),
                Name = Argument(pluginAttribute, 1),
                Version = Argument(pluginAttribute, 2),
            };

            foreach (CustomAttribute attribute in DependencyAttributes(type))
            {
                try
                {
                    plugin.Dependencies.Add(ReadDependency(attribute));
                }
                catch (Exception)
                {
                    // 这一项读不出就跳过，别的依赖照常记录。
                }
            }

            return plugin;
        }

        /// <summary>
        /// 类型自己和基类链上声明的 <c>[BepInDependency]</c>，和 BepInEx 的规则一致（它用 <c>inherit: true</c> 沿基类收集，到 <c>System.Object</c> 为止）：
        /// 基类上声明的依赖对派生的插件同样生效。
        /// </summary>
        static IEnumerable<CustomAttribute> DependencyAttributes(TypeDefinition type)
        {
            TypeDefinition current = type;
            for (int depth = 0; current != null && depth < MaxBaseDepth; depth++)
            {
                foreach (CustomAttribute attribute in current.CustomAttributes)
                {
                    if (attribute.AttributeType.FullName == BepInDependencyAttribute)
                    {
                        yield return attribute;
                    }
                }

                current = BaseDefinition(current);
            }
        }

        /// <summary>基类的定义；到 <c>System.Object</c> 为止。基类解析不了（所在程序集找不到或读不了）时返回 null，依赖就只取到这一层。</summary>
        static TypeDefinition BaseDefinition(TypeDefinition type)
        {
            if (type.BaseType == null || type.BaseType.FullName == ObjectTypeName)
            {
                return null;
            }

            try
            {
                return type.BaseType.Resolve();
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// <c>[BepInDependency]</c>：第 0 个参数是 GUID；之后的参数里，字符串是版本范围，其它的是 <c>DependencyFlags</c>（看软依赖位）。
        /// 不同的构造函数重载里 flags 的位置不同，所以不按固定下标取。
        /// </summary>
        static PluginDependencyRecord ReadDependency(CustomAttribute attribute)
        {
            var dependency = new PluginDependencyRecord { Guid = Argument(attribute, 0) };
            for (int i = 1; i < attribute.ConstructorArguments.Count; i++)
            {
                CustomAttributeArgument argument = attribute.ConstructorArguments[i];
                if (argument.Type.FullName == StringTypeName)
                {
                    dependency.VersionRange = argument.Value as string;
                }
                else
                {
                    dependency.Soft = (Convert.ToInt32(argument.Value) & SoftDependencyFlag) != 0;
                }
            }

            return dependency;
        }

        static string Argument(CustomAttribute attribute, int index)
            => attribute.ConstructorArguments.Count > index ? attribute.ConstructorArguments[index].Value as string : null;
    }
}
