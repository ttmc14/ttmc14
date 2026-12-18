using Content.Shared.Explosion;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Configures a game explosion using its center intensity and falloff.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCExplosiveSystem))]
public sealed partial class MCExplosiveComponent : Component
{
    [DataField]
    public float Power;

    [DataField]
    public float Falloff;

    [DataField]
    public ProtoId<ExplosionPrototype>? ExplosionType;

    [DataField]
    public bool ExplodeOnDestruction;
}
