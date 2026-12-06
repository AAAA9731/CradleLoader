using System;
using System.Reflection;
using PixelLiner;
using CradleLoader.Res.Pxls;

namespace CradleLoader.Res.Runtime
{
    /// <summary>
    /// 回填 <see cref="CLGameResourceAttribute"/> 字段；与 <see cref="AutoBindScanner"/> 并行但不建 <c>ModResources</c> 也不看 <see cref="CLResourceFolderAttribute"/>，因为借用原版资源不需要挂载目录。
    /// <see cref="GamePxlsLease"/> 字段立即填好，是否加载好看句柄的 <c>IsReady</c>。<c>PxlCharacter</c>/<c>MImage</c> 字段只取一次：
    /// 启动时原版还没读任何 PXLS，所以等游戏资源就绪后再取，那时原版还没加载的资源会留空并记警告。
    /// </summary>
    internal static class GameResourceBinder
    {
        internal static int BindAll()
        {
            int total = 0;

            foreach (Assembly assembly in CLAPI.Modules.PluginAssemblies)
            {
                try
                {
                    total += BindAssembly(assembly);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"binding game resources of assembly {assembly.GetName().Name}");
                }
            }

            if (total > 0)
                Plugin.Logger.LogMessage($"[CradleLoader.Res] Borrowed {total} vanilla game resources.");

            return total;
        }

        private static int BindAssembly(Assembly assembly)
        {
            int bound = 0;

            foreach (Type type in CLAPI.Types.Of(assembly))
            {
                foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                {
                    CLGameResourceAttribute attr = field.GetCustomAttribute<CLGameResourceAttribute>();
                    if (attr == null)
                        continue;

                    if (field.IsInitOnly || field.IsLiteral)
                    {
                        Plugin.Logger.LogWarning(
                            $"[CradleLoader.Res] {type.FullName}.{field.Name} is readonly/const and cannot be back-filled; skipped.");
                        continue;
                    }

                    if (!GamePxlsId.TryParse(attr.LogicalPath, out GamePxlsId id))
                    {
                        Errors.ErrorLog.ReportContent(Loader.ModulesAPI.ModNameOf(assembly) ?? assembly.GetName().Name,
                            $"[CradleLoader.Res] [CLGameResource(\"{attr.LogicalPath}\")] on {type.FullName}.{field.Name} " +
                            "is not a valid logical path (absolute paths, drive letters and \"..\" are rejected).");
                        continue;
                    }

                    try
                    {
                        if (BindField(field, id))
                            bound++;
                    }
                    catch (Exception ex)
                    {
                        CLAPI.Errors.Report(ex, $"binding {type.FullName}.{field.Name} to a vanilla game resource");
                    }
                }
            }

            return bound;
        }

        private static bool BindField(FieldInfo field, GamePxlsId id)
        {
            Type fieldType = field.FieldType;
            if (fieldType != typeof(GamePxlsLease) && fieldType != typeof(PxlCharacter) && fieldType != typeof(XX.MImage))
            {
                Assembly declaring = field.DeclaringType.Assembly;
                Errors.ErrorLog.ReportContent(Loader.ModulesAPI.ModNameOf(declaring) ?? declaring.GetName().Name,
                    $"[CradleLoader.Res] {field.DeclaringType?.FullName}.{field.Name} has type {fieldType.Name}; " +
                    $"[CLGameResource] supports {nameof(GamePxlsLease)}, {nameof(PxlCharacter)} and MImage.");
                return false;
            }

            GamePxlsLease lease = GamePxlsBridge.Borrow(id);
            if (fieldType == typeof(GamePxlsLease))
            {
                field.SetValue(null, lease);
                return true;
            }

            API.GameSessionRuntime.WhenReady(() =>
            {
                object value = fieldType == typeof(PxlCharacter) ? (object)lease.Character : lease.Image;
                if (value == null)
                {
                    Plugin.Logger.LogWarning(
                        $"[CradleLoader.Res] {field.DeclaringType?.FullName}.{field.Name} is a {fieldType.Name} but " +
                        $"\"{lease.Id}\" is not loaded by the game yet, so the field stays null. " +
                        $"Use {nameof(GamePxlsLease)} if the resource loads later.");
                }

                field.SetValue(null, value);
            });
            return true;
        }
    }
}
