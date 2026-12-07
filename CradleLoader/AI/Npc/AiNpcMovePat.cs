#nullable enable
using m2d;

namespace CradleLoader.AI;

/// <summary>
/// Move pattern installed when a behavior tree takes over a vanilla NPC. It does not move by itself; the behavior tree writes the velocity through SetVelocity.
/// While it is installed, MovePat commands from event scripts are blocked by <see cref="Patch_MovePat_CreateMovePattern"/>.
/// </summary>
internal sealed class AiNpcMovePat : M2MovePat
{
    internal AiNpcMovePat(M2EventItem mv) : base(mv, M2EventItem.MOV_PAT._OTHER) { }

    public override bool run(float fcnt) => false;
}
