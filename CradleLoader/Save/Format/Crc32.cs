namespace CradleLoader.Save.Format
{
    /// <summary>
    /// IEEE 802.3 CRC-32 (reflected, polynomial 0xEDB88320, initial and final values inverted). The save container uses it to check each partition's payload and the whole container, catching truncation and bit flips.
    /// </summary>
    internal static class Crc32
    {
        const uint Polynomial = 0xEDB88320u;

        static readonly uint[] Table = BuildTable();

        internal static uint Compute(byte[] data, int offset, int count)
        {
            uint crc = 0xFFFFFFFFu;
            int end = offset + count;
            for (int i = offset; i < end; i++)
            {
                crc = (crc >> 8) ^ Table[(crc ^ data[i]) & 0xFF];
            }

            return crc ^ 0xFFFFFFFFu;
        }

        internal static uint Compute(byte[] data) => Compute(data, 0, data.Length);

        static uint[] BuildTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint entry = i;
                for (int bit = 0; bit < 8; bit++)
                {
                    entry = (entry & 1) != 0 ? (entry >> 1) ^ Polynomial : entry >> 1;
                }

                table[i] = entry;
            }

            return table;
        }
    }
}
