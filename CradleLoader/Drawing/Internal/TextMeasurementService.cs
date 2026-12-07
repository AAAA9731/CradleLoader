using System;
using UnityEngine;
using XX;

namespace CradleLoader.Drawing.Internal
{
    /// <summary>
    /// The single reused hidden <see cref="TextRenderer"/> behind <c>DrawingAPI.MeasureText</c>.
    /// Only its laid-out pixel width and height are read and nothing visible is produced, so one instance serves the whole process.
    /// </summary>
    internal static class TextMeasurementService
    {
        static GameObject host;
        static TextRenderer renderer;
        static bool hidden;

        internal static TextMeasurement Measure(string text, TextStyle style)
        {
            if (!CradleLoader.API.GameSessionRuntime.IsReady)
            {
                throw new InvalidOperationException(
                    "Game assets are not ready yet; DrawingAPI.MeasureText cannot run before fonts finish loading.");
            }

            EnsureHost();

            TextRendererStyle.ApplyForMeasurement(renderer, style);
            renderer.Txt(text);
            renderer.Redraw(execute: true);

            if (!hidden)
            {
                MeshRenderer meshRenderer = renderer.getMeshRenderer();
                if (meshRenderer != null)
                {
                    meshRenderer.enabled = false;
                    host.SetActive(false);
                    hidden = true;
                }
            }

            return new TextMeasurement(renderer.get_swidth_px(), renderer.get_sheight_px());
        }

        static void EnsureHost()
        {
            if (host != null)
            {
                return;
            }

            host = new GameObject("CradleLoader.Drawing.TextMeasurement");
            UnityEngine.Object.DontDestroyOnLoad(host);
            renderer = host.AddComponent<TextRenderer>();
            renderer.use_valotile = false;
        }
    }
}
