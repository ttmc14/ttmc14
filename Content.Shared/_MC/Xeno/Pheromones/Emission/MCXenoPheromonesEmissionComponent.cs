using Robust.Shared.GameStates;

namespace Content.Shared._MC.Xeno.Pheromones.Emission;

/// <summary>
/// Emits one selected pheromone using a relay while the xenomorph pays the plasma upkeep.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoPheromonesEmissionSystem))]
public sealed partial class MCXenoPheromonesEmissionComponent : Component
{
    [DataField]
    public float Multiplier = 3f;

    [DataField]
    public int Range = 5;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Relay;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextPayment;
}
