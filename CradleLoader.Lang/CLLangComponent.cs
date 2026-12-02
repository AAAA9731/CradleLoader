using CradleLoader.Components;

namespace CradleLoader.Lang
{
    public sealed class CLLangComponent : CLComponent
    {
        public override string Id => "CradleLoader.Lang";

        public override int Order => 200;

        public override void Awake() => LangStrings.Register();

        public override void Start()
        {
            PlangRegistryScanner.ScanAll();
            CLAPI.Localization.RegisterResolver(PlangRuntime.Get);
        }
    }
}
