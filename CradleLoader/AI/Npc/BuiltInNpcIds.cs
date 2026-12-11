#nullable enable
using System;
using System.Collections.Generic;

namespace CradleLoader.AI;

/// <summary>
/// NPC definition ids bundled with CradleLoader.AI. They are claimed by this module's built-in <see cref="INpcBodyProvider"/>s,
/// so they are reserved for <c>.cnpc</c> registration; kept in one place so the providers and <see cref="CnpcRegistry"/> do not each repeat the literals.
/// </summary>
internal static class BuiltInNpcIds
{
    internal const string CustomBasic = "custom.basic";
    internal const string CityCasterDefault = "citycaster.default";
    internal const string CityCasterTd = "citycaster.td";
    internal const string ShadowNoel = "shadow.noel";

    static readonly HashSet<string> Reserved = new HashSet<string>(StringComparer.Ordinal)
    {
        CustomBasic, CityCasterDefault, CityCasterTd, ShadowNoel, ScriptedNoel.DefinitionId,
    };

    internal static bool IsReserved(string id) => Reserved.Contains(id);
}
