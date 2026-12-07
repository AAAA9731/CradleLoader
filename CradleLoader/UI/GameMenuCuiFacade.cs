using System;

namespace CradleLoader.UI
{
    /// <summary>
    /// Connects CUI content to the category content area of the ESC menu (<see cref="CLAPI.Game.Menu.AddCategory"/>).
    /// The category content area has a fixed size, so only <see cref="ICUI.BuildUI"/> is called, not <see cref="ICUI.GetUIWindow"/>; the window width and height declared in the .cui have no effect.
    /// </summary>
    public sealed class GameMenuCuiFacade
    {
        internal GameMenuCuiFacade() { }

        /// <summary>Adds a category on the left of the ESC menu whose content is filled by <see cref="ICUI.BuildUI"/> of <paramref name="cui"/>.</summary>
        /// <param name="displayName">Text of the category button; may be <c>&amp;&amp;key</c>.</param>
        /// <param name="cui">The CUI providing the content.</param>
        /// <param name="canEnter">Whether the category can be entered; always by default.</param>
        /// <param name="insertIndex">Insert position, same rules as <see cref="CLAPI.Game.Menu.AddCategory"/>; -1 appends.</param>
        /// <returns>The assigned CATEG integer value.</returns>
        public int AddCategory(string displayName, ICUI cui, Func<bool> canEnter = null, int insertIndex = -1)
        {
            if (cui == null)
            {
                throw new ArgumentNullException(nameof(cui));
            }

            return CLAPI.Game.Menu.AddCategory(displayName, cui.BuildUI, canEnter, insertIndex);
        }

        /// <summary>Same as above, with the CUI looked up by name (<c>mod Id/file name</c>) when the category is first opened (an auto-registered one is created then).</summary>
        /// <exception cref="ArgumentException"><paramref name="cuiName"/> is not registered.</exception>
        public int AddCategory(string displayName, string cuiName, Func<bool> canEnter = null, int insertIndex = -1)
        {
            if (!CUIManager.IsRegistered(cuiName))
            {
                throw new ArgumentException(CUIManager.NotRegistered(cuiName), nameof(cuiName));
            }

            return CLAPI.Game.Menu.AddCategory(displayName, designer => CUIManager.Get(cuiName).Handler.BuildUI(designer), canEnter, insertIndex);
        }
    }
}
