using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.Mono.Bootstrap;
using CradleLoader.Loader;
using CradleLoader.Loader.Packages;

namespace CradleLoader.Errors
{
    /// <summary>
    /// 错误该记在哪个模组头上：从堆栈里找第一个属于插件的帧。只认 BepInEx 插件所在的程序集；
    /// 原版、运行库、框架以及运行期生成的方法（Harmony 补丁壳）一律跳过。CradleLoader 自己的帧只在找不到别的插件时才算数，
    /// 因为模组调用 CradleLoader 的接口出错时，最上面几帧总是 CradleLoader。
    /// </summary>
    internal static class Culprits
    {
        static readonly Assembly Self = typeof(Plugin).Assembly;

        /// <summary>Unity 堆栈文本里的类型名 → 所在插件程序集（不是插件的类型存 null），只在出错时查，缓存起来。</summary>
        static readonly Dictionary<string, Assembly> typeOwners = new(StringComparer.Ordinal);

        /// <summary>程序集所属插件的显示名；不是插件返回 null。</summary>
        internal static string NameOf(Assembly assembly)
        {
            if (assembly == null)
            {
                return null;
            }

            if (assembly == Self)
            {
                return MyPluginInfo.PLUGIN_NAME;
            }

            PluginInfo info = PluginOf(assembly);
            return info?.Metadata?.Name;
        }

        /// <summary>按异常堆栈找来源：从最内层异常往外、每层从栈顶往下，第一个非 CradleLoader 的插件帧胜出。</summary>
        internal static Assembly FromStack(Exception exception)
        {
            var chain = new List<Exception>();
            for (Exception e = exception; e != null; e = e.InnerException)
            {
                chain.Add(e);
            }

            Assembly fallback = null;
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                StackFrame[] frames = new StackTrace(chain[i], false).GetFrames();
                if (frames == null)
                {
                    continue;
                }

                foreach (StackFrame frame in frames)
                {
                    Assembly assembly = frame.GetMethod()?.DeclaringType?.Assembly;
                    if (assembly == Self)
                    {
                        fallback ??= assembly;
                    }
                    else if (assembly != null && PluginOf(assembly) != null)
                    {
                        return assembly;
                    }
                }
            }

            return fallback;
        }

        /// <summary>
        /// 先按异常堆栈找；只找到 CradleLoader 自己时，再从当前调用栈往上找调用方模组。
        /// 用在 CradleLoader 拦下别人代码抛出的异常的地方：异常堆栈只到拦截点为止，调接口的模组在它上面。
        /// </summary>
        internal static Assembly FromStackOrCaller(Exception exception)
        {
            Assembly fromStack = FromStack(exception);
            if (fromStack != null && fromStack != Self)
            {
                return fromStack;
            }

            StackFrame[] frames = new StackTrace(1, false).GetFrames();
            if (frames != null)
            {
                foreach (StackFrame frame in frames)
                {
                    Assembly assembly = frame.GetMethod()?.DeclaringType?.Assembly;
                    if (assembly != null && assembly != Self && PluginOf(assembly) != null)
                    {
                        return assembly;
                    }
                }
            }

            // 调用方也不是别的模组：那就是 CradleLoader 自己调的。
            return Self;
        }

        /// <summary>
        /// 按 Unity 给的堆栈文本找来源，规则同 <see cref="FromStack"/>。每行形如 <c>Ns.Type.Method (args) [0x0] in &lt;...&gt;:0</c>
        /// 或 <c>Ns.Type:Method(args)</c>；解析不了的行跳过。
        /// </summary>
        internal static Assembly FromStackText(string stackTrace)
        {
            if (string.IsNullOrEmpty(stackTrace))
            {
                return null;
            }

            Assembly fallback = null;
            foreach (string raw in stackTrace.Split('\n'))
            {
                Assembly assembly = OwnerOfType(TypeNameOf(raw.Trim()));
                if (assembly == Self)
                {
                    fallback ??= assembly;
                }
                else if (assembly != null)
                {
                    return assembly;
                }
            }

            return fallback;
        }

        /// <summary>从一行堆栈里取出类型全名；<c>(wrapper ...)</c> 这类生成代码的行返回 null。</summary>
        static string TypeNameOf(string line)
        {
            if (line.StartsWith("at ", StringComparison.Ordinal))
            {
                line = line.Substring(3);
            }

            if (line.Length == 0 || line[0] == '(')
            {
                return null;
            }

            int paren = line.IndexOf('(');
            string member = (paren > 0 ? line.Substring(0, paren) : line).Trim();
            int split = member.IndexOf(':');
            if (split < 0)
            {
                split = member.LastIndexOf('.');
            }

            if (split <= 0)
            {
                return null;
            }

            string type = member.Substring(0, split);
            int generic = type.IndexOf('[');
            if (generic > 0)
            {
                type = type.Substring(0, generic);
            }

            return type.Replace('/', '+');
        }

        static Assembly OwnerOfType(string typeName)
        {
            if (typeName == null)
            {
                return null;
            }

            lock (typeOwners)
            {
                if (typeOwners.TryGetValue(typeName, out Assembly cached))
                {
                    return cached;
                }

                Assembly found = null;
                foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies)
                {
                    if (assembly.GetType(typeName, false) != null)
                    {
                        found = assembly;
                        break;
                    }
                }

                typeOwners[typeName] = found;
                return found;
            }
        }

        /// <summary>程序集对应的插件；插件还在加载、实例还没建出来时按 dll 路径比对。</summary>
        static PluginInfo PluginOf(Assembly assembly)
        {
            // 模组包 Assemblies/ 里的程序集记在为包生成的插件头上。按 Id 查：包的 Awake 期间插件已经登记，但 Instance 还没赋值。
            ModPackage package = ModPackageRegistry.Of(assembly);
            if (package?.Id != null && UnityChainloader.Instance != null
                && UnityChainloader.Instance.Plugins.TryGetValue(package.Id, out PluginInfo packageInfo))
            {
                return packageInfo;
            }

            string location = SafeLocation(assembly);
            foreach (PluginInfo info in CLAPI.Modules.Plugins)
            {
                if (info.Instance != null)
                {
                    if (info.Instance.GetType().Assembly == assembly)
                    {
                        return info;
                    }
                }
                else if (location != null && info.Location != null
                         && string.Equals(Path.GetFullPath(info.Location), location, StringComparison.OrdinalIgnoreCase))
                {
                    return info;
                }
            }

            return null;
        }

        static string SafeLocation(Assembly assembly)
        {
            try
            {
                string location = assembly.Location;
                return string.IsNullOrEmpty(location) ? null : Path.GetFullPath(location);
            }
            catch (Exception)
            {
                // 动态程序集没有位置，读 Location 会抛。
                return null;
            }
        }
    }
}
