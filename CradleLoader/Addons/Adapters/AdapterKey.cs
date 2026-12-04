using System.Text;
using CradleLoader.Addons.Definitions;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>Addons id → 原版字符串 key。可读的 slug 便于排查，尾部散列区分不同的 id 并保持稳定。</summary>
    internal static class AdapterKey
    {
        private const int MaxSlugLength = 64;

        internal static string For(string kind, string id) =>
            "cl_" + kind + "_" + Slug(id) + "_" + StableHash.Of(id);

        private static string Slug(string id)
        {
            var slug = new StringBuilder(MaxSlugLength);
            foreach (char character in id)
            {
                if (slug.Length == MaxSlugLength)
                {
                    break;
                }

                slug.Append(char.IsLetterOrDigit(character) ? char.ToLowerInvariant(character) : '_');
            }

            return slug.ToString();
        }
    }
}
