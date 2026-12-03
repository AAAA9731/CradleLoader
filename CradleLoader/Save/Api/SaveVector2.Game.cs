using UnityEngine;

namespace CradleLoader.Save
{
    /// <summary>游戏运行时目标专属：把 <see cref="SaveVector2"/> 接到引擎类型 <see cref="Vector2"/> 上。</summary>
    public readonly partial struct SaveVector2
    {
        public static implicit operator Vector2(SaveVector2 v) => new Vector2(v.X, v.Y);

        public static implicit operator SaveVector2(Vector2 v) => new SaveVector2(v.x, v.y);
    }
}
