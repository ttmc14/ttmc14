using Content.Shared.Stealth.Components;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Loki;

/// <summary>
/// Tracks the cloak granted to a wearer by Loki.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
[Access(typeof(MCModuleLokiSystem))]
public sealed partial class MCModuleLokiCloakComponent : Component
{
    [AutoPausedField, ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ExpiresAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public StealthComponent? Stealth;
}
