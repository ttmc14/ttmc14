using Content.Shared.Movement.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._MC.Xeno.Abilities.King.Conqueror;

/// <summary>
/// Stores the King strain's toggled abilities, block reserve, and active punch sequence.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(MCXenoConquerorSystem))]
public sealed partial class MCXenoConquerorComponent : Component
{
    [DataField]
    public float MaxEndurance = 1200f;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public float Endurance = 1200f;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool Blocking;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool BlockBroken;

    [ViewVariables(VVAccess.ReadWrite)]
    public bool DashEnabled;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool WillEnabled;

    [ViewVariables(VVAccess.ReadWrite)]
    public MoveButtons LastDirection;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan LastTap;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextDash;

    [ViewVariables(VVAccess.ReadWrite), AutoPausedField]
    public TimeSpan NextFinisher;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan ComboExpiresAt;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public string ComboSequence = string.Empty;
}
