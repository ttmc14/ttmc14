using Content.Shared._MC.Stealth;
using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Vehicle.Unmanned.Components;

/// <summary>
/// Tracks the scout's pending activation, active cloak and recovery interval.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCScoutCloakSystem))]
public sealed partial class MCScoutCloakComponent : Component
{
    [DataField]
    public float ChargeTime = 3f;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromMinutes(1);

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(12);

    [DataField]
    public SoundSpecifier? ChargeSound;

    [DataField]
    public SoundSpecifier? ActivateSound;

    [DataField]
    public SoundSpecifier? DeactivateSound;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? ChargingAudio;

    [ViewVariables(VVAccess.ReadWrite)]
    public MCFullInvisibilityComponent? ActiveInvisibility;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Action;

    [ViewVariables(VVAccess.ReadWrite)]
    public DoAfterId? Pending;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan? Expires;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan Ready;
}
