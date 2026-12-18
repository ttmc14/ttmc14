using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Evolution.Primordial;

/// <summary>
/// Tracks the Primordial tiers purchased for this hive.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoPrimordialSystem))]
public sealed partial class MCXenoHivePrimordialComponent : Component
{
    [DataField, AutoNetworkedField]
    public HashSet<int> Unlocked = [];
}
