using System;
using System.Reflection;
using PixelLiner;
using CradleLoader.Res.Pxls;

namespace CradleLoader.Res.Runtime
{
    /// <summary>
    /// Fills <see cref="CLGameResourceAttribute"/> fields; runs alongside <see cref="AutoBindScanner"/> but creates no <c>ModResources</c> and ignores <see cref="CLResourceFolderAttribute"/>, because borrowing game resources needs no mount folder.
    /// <see cref="GamePxlsLease"/> fields are filled immediately; whether loaded is the handle's <c>IsReady</c>. <c>PxlCharacter</c>/<c>MImage</c> fields are read once:
    /// at startup the game has not read any PXLS, so they are read after game assets are ready; resources the game has not loaded by then stay empty with a warning.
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
