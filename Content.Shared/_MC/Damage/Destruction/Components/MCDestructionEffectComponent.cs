using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Damage.Destruction.Components;

/// <summary>
/// Selects the cosmetic effect played at the entity's position on destruction.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCDestructionEffectSystem))]
public sealed partial class MCDestructionEffectComponent : Component
{
    [DataField(required: true)]
    public ProtoId<MCDestructionEffectPrototype> Effect;
}
