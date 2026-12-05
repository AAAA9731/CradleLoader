#nullable enable
using m2d;

namespace CradleLoader.AI;

/// <summary>
/// 行为树接管原版 NPC 时安装的移动模式。自己不移动，速度由行为树经 SetVelocity 写入。
/// 挂着它时，事件脚本的 MovePat 命令被 <see cref="Patch_MovePat_CreateMovePattern"/> 挡住。
/// </summary>
internal sealed class AiNpcMovePat : M2MovePat
{
    internal AiNpcMovePat(M2EventItem mv) : base(mv, M2EventItem.MOV_PAT._OTHER) { }

    public override bool run(float fcnt) => false;
}
