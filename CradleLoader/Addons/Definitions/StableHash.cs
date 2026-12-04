using System.Text;

namespace CradleLoader.Addons.Definitions
{
    /// <summary>
    /// FNV-1a 32 位散列，给 Addons id 生成原版 key 的稳定后缀（见 <c>AdapterKey</c>）。结果与进程和版本无关，可以写进存档和生成代码。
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
