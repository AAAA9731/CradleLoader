using nel;
using XX;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        public static partial class Game
        {
            /// <summary>
            /// 剧情进度：具名全局旗标（原版 GFB）、具名全局计数器（GFC）、剧情标记（SF）和主进度（PVV）。
            /// 都会写进存档，不随场景、事件或地图切换回滚；写入方法返回是否实际写入。
            /// </summary>
            /// <remarks>
            /// GFB、GFC 底层是位数组，键名经名字表映射到下标，没登记的键会落到不确定的下标、踩坏别的旗标，所以写入方法先查键名，未定义时不写。
            /// SF 是字符串键字典，没有这个限制；SF 的任何改动（不论谁改）都发 <c>CLAPI.Game.Callbacks.StoryFlagChanged</c>。
            /// </remarks>
            public static class Progress
            {
                /// <summary>判断全局旗标系统是否已经初始化；读档之前它是空的，读写都不生效。</summary>
                public static bool IsReady => GF.initted;

                // ---- 具名全局旗标（原版 GFB）----

                /// <summary>当前游戏版本是否定义了这个旗标键名。</summary>
                public static bool HasFlag(string key) => !string.IsNullOrEmpty(key) && GF.Onamed_b.ContainsKey(key);

                /// <summary>读取具名全局旗标；键名未定义时返回 <c>false</c>。</summary>
                public static bool GetFlag(string key)
                    => HasFlag(key) && IsReady && GF.getB(key);

                /// <summary>写入具名全局旗标并返回是否实际写入；键名未定义时不写，返回 <c>false</c>。</summary>
                public static bool SetFlag(string key, bool value)
                    => HasFlag(key) && IsReady && Run(() => GF.setB(key, value));

                // ---- 具名全局计数器（原版 GFC）----

                /// <summary>当前游戏版本是否定义了这个计数器键名。</summary>
                public static bool HasCounter(string key) => !string.IsNullOrEmpty(key) && GF.Onamed_c.ContainsKey(key);

                /// <summary>读取具名全局计数器；键名未定义时返回 <c>0</c>。计数器在原版是无符号的。</summary>
                public static uint GetCounter(string key)
                    => HasCounter(key) && IsReady ? GF.getC(key) : 0u;

                /// <summary>写入具名全局计数器并返回是否实际写入；键名未定义时不做任何事。</summary>
                public static bool SetCounter(string key, uint value)
                    => HasCounter(key) && IsReady && Run(() => GF.setC(key, value));
                // ---- 剧情标记（原版 SF）----

                /// <summary>读取剧情标记的整数值；键不存在时返回 <c>0</c>。剧情标记的键不需要预先定义。</summary>
                public static int GetStoryFlag(string key)
                    => string.IsNullOrEmpty(key) || COOK.Osf == null ? 0 : COOK.getSF(key);

                /// <summary>
                /// 写入剧情标记并返回是否实际写入；改动会发 <c>CLAPI.Game.Callbacks.StoryFlagChanged</c>。
                /// 原版按字节存，写入前把值夹到 0–255，超出的会悄悄变成边界值，所以这里直接拒绝，不写入。
                /// </summary>
                /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="value"/> 不在 0–255 之间。</exception>
                public static bool SetStoryFlag(string key, int value)
                {
                    if (value < 0 || value > 255)
                    {
                        throw new System.ArgumentOutOfRangeException(nameof(value), value, "Story flags are stored as bytes; the value must be 0 to 255.");
                    }

                    return !string.IsNullOrEmpty(key) && COOK.Osf != null && Run(() => COOK.setSF(key, value));
                }

                /// <summary>判断剧情标记是否为非零值。</summary>
                public static bool HasStoryFlag(string key) => GetStoryFlag(key) != 0;

                // ---- 主进度（原版 PVV）----

                /// <summary>推进主进度并返回是否实际写入。</summary>
                /// <remarks>
                /// 固定按非绝对方式调用原版 <c>PVV</c>。<c>PVV_ABSOLUTE</c> 走同一个方法的第二个参数，含义没有验证过，不开放。
                /// </remarks>
                public static bool SetMainProgress(int value)
                    => value >= 0 && IsReady && Run(() => GF.setPVV(value, false));

                /// <summary>把一次写入包成表达式：写完返回 <c>true</c>，原版的异常原样抛出。</summary>
                static bool Run(System.Action write)
                {
                    write();
                    return true;
                }
            }
        }
    }
}
