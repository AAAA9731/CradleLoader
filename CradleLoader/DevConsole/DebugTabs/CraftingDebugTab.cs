using System.Collections.Generic;
using CradleLoader.Crafting;
using CradleLoader.Crafting.Authoring;
using UnityEngine;

namespace CradleLoader.DevConsole
{
    /// <summary>Crafting tab: each mod's custom recipes (read-only), showing key, how it is learned, install result and whether it is currently learned.</summary>
    internal sealed class CraftingDebugTab : IDebugTab
    {
        private const float IdWidth = 120f;
        private const float KeyWidth = 220f;
        private const float KindWidth = 80f;
        private const float UnlockWidth = 60f;
        private const float StatusWidth = 80f;
        private const float LearnedWidth = 60f;

        public string Title => "Crafting";

        public bool Available => true;

        public void Shown()
        {
        }

        public void Hidden()
        {
        }

        public void Draw()
        {
            IReadOnlyList<CraftEntry> entries = CraftRegistry.Entries;
            int installed = 0;
            foreach (CraftEntry entry in entries)
            {
                if (entry.State == CraftState.Installed) installed++;
            }

            GUILayout.Label("Custom recipes: " + entries.Count + " found, " + installed + " installed");
            foreach (string error in CraftRegistry.TableErrors)
            {
                GUILayout.Label("Unreadable table: " + error);
            }

            if (entries.Count == 0)
            {
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Mod", GUILayout.Width(IdWidth));
            GUILayout.Label("Id", GUILayout.Width(IdWidth));
            GUILayout.Label("Key", GUILayout.Width(KeyWidth));
            GUILayout.Label("Kind", GUILayout.Width(KindWidth));
            GUILayout.Label("Unlock", GUILayout.Width(UnlockWidth));
            GUILayout.Label("Status", GUILayout.Width(StatusWidth));
            GUILayout.Label("Learned", GUILayout.Width(LearnedWidth));
            GUILayout.Label("Reason", GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();

            foreach (CraftEntry entry in entries)
            {
                CctRecipe recipe = entry.Recipe;
                bool isInstalled = entry.State == CraftState.Installed;
                GUILayout.BeginHorizontal();
                GUILayout.Label(entry.ModId, GUILayout.Width(IdWidth));
                GUILayout.Label(entry.RecipeId ?? "", GUILayout.Width(IdWidth));
                GUILayout.Label(entry.Key ?? "-", GUILayout.Width(KeyWidth));
                GUILayout.Label(recipe == null ? "-" : recipe.Kind.ToString(), GUILayout.Width(KindWidth));
                GUILayout.Label(recipe == null ? "-" : recipe.Unlock.ToString(), GUILayout.Width(UnlockWidth));
                GUILayout.Label(entry.State.ToString(), GUILayout.Width(StatusWidth));
                GUILayout.Label(isInstalled && CLAPI.Crafting.IsUnlocked(entry.Key) ? "yes" : "no", GUILayout.Width(LearnedWidth));
                GUILayout.Label(entry.Reason ?? "", GUILayout.ExpandWidth(true));
                GUILayout.EndHorizontal();
            }
        }
    }
}
