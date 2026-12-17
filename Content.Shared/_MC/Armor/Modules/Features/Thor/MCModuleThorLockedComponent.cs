using Robust.Shared.GameStates;
using Robust.Shared.Physics;

namespace Content.Shared._MC.Armor.Modules.Features.Thor;

/// <summary>
/// Marks a wearer immobilized and protected by Thor.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
[Access(typeof(MCModuleThorSystem))]
public sealed partial class MCModuleThorLockedComponent : Component
{
    [AutoPausedField, ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public BodyType? PreviousBodyType;
}
