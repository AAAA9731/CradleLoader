using System.Linq;
using CradleLoader.Magic.Game;
using UnityEngine;

namespace CradleLoader.DevConsole
{
    /// <summary>Magic tab: registered custom magic (read-only).</summary>
    internal sealed class MagicDebugTab : IDebugTab
    {
        private const float IdWidth = 220f;
        private const float KindWidth = 80f;

        public string Title => "Magic";

        public bool Available => true;

        public void Shown()
        {
        }

        public void Hidden()
        {
        }

        public void Draw()
        {
            if (!MagicRegistry.IsReady)
            {
                GUILayout.Label("The magic registry isn't ready yet.");
                return;
            }

            var all = MagicRegistry.All.OrderBy(r => (int)r.Kind).ToList();
            GUILayout.Label("Custom magic: " + all.Count + " registered");
            if (all.Count == 0)
            {
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Id", GUILayout.Width(IdWidth));
            GUILayout.Label("Name", GUILayout.ExpandWidth(true));
            GUILayout.Label("MGKIND", GUILayout.Width(KindWidth));
            GUILayout.EndHorizontal();

            foreach (MagicRegistration registration in all)
            {
                var definition = registration.Definition;
                GUILayout.BeginHorizontal();
                GUILayout.Label(definition.Id, GUILayout.Width(IdWidth));
                GUILayout.Label(definition.Name ?? string.Empty, GUILayout.ExpandWidth(true));
                GUILayout.Label(((int)registration.Kind).ToString(), GUILayout.Width(KindWidth));
                GUILayout.EndHorizontal();
            }
        }
    }
}
