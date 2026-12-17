using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Abilities.Warlock.Shield.Components;

/// <summary>
/// Tracks the psychic shield's durability, owner and intercepted shots until release.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(MCSharedXenoShieldSystem))]
public sealed partial class MCXenoShieldInstanceComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public List<EntityUid> Projectiles = [];

    /// <summary>
    /// Remaining forward range of each captured laser. Its transform stores the incoming direction relative to the shield.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityUid, float> CapturedLasers = [];

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public EntityUid OwnerUid;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool Terminating;

    [DataField, AutoNetworkedField]
    public float Integrity = 350f;

    [DataField, AutoNetworkedField]
    public float IntegrityMax = 350f;
}
