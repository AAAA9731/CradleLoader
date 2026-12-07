using System.Reflection;

namespace CradleLoader.UI
{
    /// <summary>
    /// CUIs shared by name: registration, lookup and display control. Get it from <see cref="UIAPI.Cui"/>.
    /// The name is <c>mod Id/file name</c> (see <see cref="NameFor"/>), for example <c>MyMod/Settings</c>.
    /// </summary>
    public sealed class CuiRegistry
    {
        internal CuiRegistry() { }

        /// <summary>
        /// <see cref="ICUI.Name"/> of generated code: <c>mod Id/file name</c>, so two mods with a Settings.cui do not collide.
        /// Mod Id: assemblies in a mod package use the package Id; other assemblies use the assembly name.
        /// </summary>
        public string NameFor(Assembly assembly, string fileName) => CUIManager.QualifiedName(assembly, fileName);

        /// <summary>Registers a CUI as an instance shared by name; those marked with <see cref="CUIAutoRegistrationAttribute"/> are registered automatically (generated classes are created on the first lookup by name).</summary>
        /// <exception cref="System.ArgumentException">A CUI with the same name is already registered.</exception>
        public CUIRuntime Register(ICUI cui) => CUIManager.Register(cui);

        /// <summary>Gets the shared runtime instance by name; one auto-registered but not created yet is created now (exceptions from the constructor propagate).</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> is not registered.</exception>
        public CUIRuntime Get(string name) => CUIManager.Get(name);

        /// <summary>Same as <see cref="Get"/>, but returns false instead of throwing when not registered.</summary>
        public bool TryGet(string name, out CUIRuntime runtime) => CUIManager.TryGet(name, out runtime);

        /// <summary>Whether the name is registered (auto-registered without an instance yet counts too); only checks, does not create.</summary>
        public bool IsRegistered(string name) => CUIManager.IsRegistered(name);

        /// <summary>Shows; builds first if not built yet (GetUIWindow + BuildUI).</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> is not registered.</exception>
        public void Show(string name) => CUIManager.Get(name).Show();

        /// <summary>Hides without destroying; can be shown again with <see cref="Show"/>.</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> is not registered.</exception>
        public void Hide(string name) => CUIManager.Created(name)?.Hide();

        /// <summary>Destroys and unregisters the name, which can then be registered again. An auto-registered one not created yet only has its name unregistered.</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> is not registered.</exception>
        public void Close(string name)
        {
            if (!CUIManager.ForgetPending(name))
            {
                CUIManager.Get(name).Destroy();
            }
        }

        /// <summary>Gives this CUI the game's input focus; does nothing if not shown.</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> is not registered.</exception>
        public void Focus(string name) => CUIManager.Created(name)?.Focus();

        /// <summary><see cref="CUIState.Unbuilt"/> for an auto-registered one not created yet (this does not create it).</summary>
        /// <exception cref="System.ArgumentException"><paramref name="name"/> is not registered.</exception>
        public CUIState GetState(string name) => CUIManager.Created(name)?.State ?? CUIState.Unbuilt;
    }
}
