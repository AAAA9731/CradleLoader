namespace CradleLoader.API
{
    /// <summary>前台背景音乐的曲目信息（原版用 sheet + cue 两个字符串描述一首曲子，没有对应的对象）。</summary>
    public sealed class GameBgmTrack
    {
        internal GameBgmTrack(string timing, string cue)
        {
            Timing = timing;
            Cue = cue;
        }

        /// <summary>曲目所属的音频 sheet（游戏称之为 timing）。</summary>
        public string Timing { get; }

        /// <summary>曲目的 cue 名。</summary>
        public string Cue { get; }

        public override string ToString() => $"{Timing}/{Cue}";
    }
}
