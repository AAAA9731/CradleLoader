using m2d;
using nel;

namespace CradleLoader.API
{
    /// <summary>
    /// How common root references are obtained is gathered here, so differences between game versions are changed in one place.
    /// Each property only reads fields and passes nulls through; returns <c>null</c> when the object is not ready.
    /// </summary>
    internal static class GameBinding
    {
        /// <summary>The current map; <c>null</c> when no map is loaded (title screen, while loading a save).</summary>
        internal static Map2d CurrentMap => M2DBase.Instance?.curMap;

        /// <summary>The Nel-side M2D. Weather, danger level and inventories all hang off it.</summary>
        internal static NelM2DBase NelM2D => M2DBase.Instance as NelM2DBase;

        /// <summary>The player character on the map; <c>null</c> when absent. Taken from the current map's <c>getKeyPr()</c>.</summary>
        internal static PR Player => CurrentMap?.getKeyPr() as PR;

        /// <summary>Item manager: storages such as inventory, valuables and enhancers, and drops all hang off it.</summary>
        internal static NelItemManager ItemManager => NelM2D?.IMNG;

        /// <summary>The player's main inventory; <c>null</c> when there is no player or the item manager is not built yet.</summary>
        internal static ItemStorage Inventory => ItemManager?.getInventory();

        /// <summary>Valuables storage.</summary>
        internal static ItemStorage PreciousStorage => ItemManager?.StPrecious;

        /// <summary>Enhancer storage.</summary>
        internal static ItemStorage EnhancerStorage => ItemManager?.StEnhancer;

        /// <summary>Quest tracker.</summary>
        internal static QuestTracker Quests => NelM2D?.QUEST;

        /// <summary>The current in-game menu object; <c>null</c> when the menu is not built yet.</summary>
        internal static nel.gm.UiGameMenu Menu => NelM2D?.GM;

        /// <summary>Day/night, weather and danger level controller.</summary>
        internal static NightController Night => NelM2D?.NightCon;

        /// <summary>The active key mapping object; each action's input state is stored as a float (meaning: see <see cref="InputBinding"/>).</summary>
        internal static XX.KEY KeyAssign => XX.IN.getCurrentKeyAssignObject();
    }
}
