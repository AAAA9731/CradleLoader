using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// <see cref="TextRenderer"/> cache for one text command: Screen uses it for visible rendering (<c>visible: true</c>, Valotile on);
    /// Map uses it as a hidden glyph cache (<c>visible: false</c>, its own MeshRenderer off, only the generated mesh copied into the Effect Mesh; see <see cref="MapDrawingBackend"/>).
    /// Relayout happens only when the text or style actually changes; position/opacity changes take each backend's cheap path.
    /// </summary>
    internal sealed class TextMeshCacheEntry
    {
        readonly bool visible;
        string lastText;
        TextStyle lastStyle;

        internal TextMeshCacheEntry(GameObject parent, int layer, string debugName, bool visible)
        {
            this.visible = visible;
            Host = new GameObject(debugName);
            Host.transform.SetParent(parent.transform, worldPositionStays: false);
            Host.layer = layer;
            Renderer = Host.AddComponent<TextRenderer>();
            Renderer.use_valotile = visible;
        }

        internal GameObject Host { get; private set; }

        internal TextRenderer Renderer { get; private set; }

        internal bool IsDisposed => Host == null;

        /// <summary>Relays out on demand: returns immediately when neither text nor style changed, without rebuilding the glyph mesh.</summary>
        internal void UpdateContent(string text, TextStyle style)
        {
            if (text == lastText && style.Equals(lastStyle))
            {
                return;
            }

            TextRendererStyle.Apply(Renderer, style);
            Renderer.Txt(text);
            Renderer.Redraw(execute: true);
            lastText = text;
            lastStyle = style.Clone();

            if (!visible)
            {
                MeshRenderer meshRenderer = Renderer.getMeshRenderer();
                if (meshRenderer != null)
                {
                    meshRenderer.enabled = false;
                }
                Host.SetActive(false);
            }
        }

        internal void Dispose()
        {
            if (Host != null)
            {
                UnityEngine.Object.Destroy(Host);
            }
            Host = null;
            Renderer = null;
        }
    }
}
