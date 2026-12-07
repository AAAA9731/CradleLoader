namespace CradleLoader.Save.Format
{
    /// <summary>One partition in the container: framing metadata + uninterpreted payload bytes.</summary>
    internal sealed class SavePartitionRecord
    {
        internal SavePartitionRecord(string id, ushort schemaVersion, ushort flags, byte[] payload)
        {
            Id = id;
            SchemaVersion = schemaVersion;
            Flags = flags;
            Payload = payload;
        }

        internal string Id { get; }

        internal ushort SchemaVersion { get; }

        internal ushort Flags { get; }

        internal byte[] Payload { get; }

        /// <summary>The payload CRC does not match the record; this data cannot be used.</summary>
        internal bool PayloadDamaged { get; set; }
    }
}
