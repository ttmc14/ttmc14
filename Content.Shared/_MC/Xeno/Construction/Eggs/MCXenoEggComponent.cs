using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.Construction.Eggs;

/// <summary>
/// Tracks a growing, ready or empty hive egg.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoEggSystem))]
public sealed partial class MCXenoEggComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan ReadyAt;

    [ViewVariables(VVAccess.ReadWrite)]
    public MCXenoEggStage Stage;
}

[Serializable, NetSerializable]
public enum MCXenoEggStage : byte
{
    Growing,
    Ready,
    Empty,
}

[Serializable, NetSerializable]
public enum MCXenoEggVisuals : byte
{
    Stage,
}
