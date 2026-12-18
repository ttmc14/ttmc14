using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities.Spitter.Globadier;

/// <summary>
/// Spawns a Globadier mine's payload when a hostile mob steps on it.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoGlobadierMineSystem))]
public sealed partial class MCXenoGlobadierMineComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Payload;
}
