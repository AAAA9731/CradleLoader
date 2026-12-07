using System.Text;

namespace CradleLoader.Addons.Definitions
{
    /// <summary>
    /// FNV-1a 32-bit hash that gives Addons ids a stable vanilla-key suffix (see <c>AdapterKey</c>). The result does not depend on process or version, so it can be written into saves and generated code.
    /// </summary>
    internal static class StableHash
    {
        internal static string Of(string value)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (byte valueByte in Encoding.UTF8.GetBytes(value))
                {
                    hash ^= valueByte;
                    hash *= 16777619;
                }

                return hash.ToString("x8");
            }
        }
    }
}
