using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Weapons.Range.Aimed;

/// <summary>
/// Stores a weapon's aimed fire settings and whether the mode is active.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(MCAimedShootSystem))]
public sealed partial class MCAimedShootComponent : Component
{
    [DataField]
    public EntProtoId ActionId = "MCActionToggleAimedShoot";

    [DataField, AutoNetworkedField]
    public float AimFireModifier = 1;

    [DataField, AutoNetworkedField]
    public float AimSpeedModifier = 1;

    [DataField, AutoNetworkedField]
    public float AimSpreadModifier = 1;

    [DataField, AutoNetworkedField]
    public bool IffFollowsAim = true;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public EntityUid? Action;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool Active;
}
