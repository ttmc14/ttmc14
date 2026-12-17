using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Binocular.Components;

/// <summary>
/// Tracks the active optical module and its camera settings.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(MCModuleBinocularSystem))]
public sealed partial class MCModuleBinocularActiveComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid Module;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public Vector2 Zoom = new(1.25f, 1.25f);

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public Vector2 Offset;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool CanMove;
}
