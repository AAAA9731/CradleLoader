using CradleLoader.Components;

namespace CradleLoader.Res
{
    public sealed class CLResComponent : CLComponent
    {
        public override string Id => "CradleLoader.Res";

        public override int Order => 100;

        public override void Awake() => ResStrings.Register();

        public override void Start() => Runtime.ResRuntime.Init();
    }
}
