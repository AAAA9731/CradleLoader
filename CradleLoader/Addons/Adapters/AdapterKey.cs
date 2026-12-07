using System.Text;
using CradleLoader.Addons.Definitions;

namespace CradleLoader.Addons.Adapters
{
    /// <summary>Addons id → vanilla string key. A readable slug helps debugging; a trailing hash tells ids apart and stays stable.</summary>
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
