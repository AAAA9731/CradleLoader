using System;

namespace CradleLoader.Save
{
    /// <summary>
    /// Marks a mod data class saved with the game save. CradleLoader scans and registers it after all plugins load; get this run's instance with <see cref="SaveAPI.Get{T}"/>.
    /// </summary>
    /// <remarks>
    /// Requirements: a non-abstract, non-generic class with a public parameterless constructor; the constructed object is the new game's initial value.
    /// Stored with the game's own Newtonsoft.Json (reference Newtonsoft.Json.dll in the game's Managed): public fields and public read/write properties; read-only fields and properties are not stored.
    /// <c>[JsonIgnore]</c> excludes a member, <c>[JsonProperty]</c> includes a non-public member.
    /// On load, members missing from the save keep their constructed values and extra members in the save are ignored; collection members are replaced whole by the saved ones, not merged with the constructed ones.
    /// Unity's <c>Vector2</c>, <c>Vector3</c>, <c>Vector2Int</c>, <c>Vector3Int</c> and <c>Color</c> can be stored directly; other Unity structs need a custom converter marked on the member with <c>[JsonConverter]</c>.
    /// </remarks>
    /// <example>
    /// <code>
    /// [CLSaveData("mymod/main", Version = 1)]
    /// public class MyData
    /// {
    ///     public int Kills;
    ///     public List&lt;int&gt; Unlocked = new();
    /// }
    ///
    /// CLAPI.Save.Get&lt;MyData&gt;().Kills++;
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class CLSaveDataAttribute : Attribute
    {
        /// <summary>Marks the class as save data with partition ID <paramref name="id"/>.</summary>
        /// <param name="id">Partition ID, unique across all mods; do not change it after release. ASCII letters, digits and <c>. - _ /</c>, at most 128 bytes, must not start or end with <c>/</c> or contain <c>//</c>; <c>modId/name</c> is recommended.</param>
        public CLSaveDataAttribute(string id) => Id = id;

        /// <summary>Partition ID used to find this data in the save; see the constructor for the rules.</summary>
        public string Id { get; }

        /// <summary>Data format version, 1 to 65535. Increment it when a member's meaning changes and migrate on load with <see cref="ICLSaveDataLoaded.OnLoaded"/>; when the saved version is higher, this data is reset to its initial value.</summary>
        public int Version { get; set; } = 1;
    }
}
