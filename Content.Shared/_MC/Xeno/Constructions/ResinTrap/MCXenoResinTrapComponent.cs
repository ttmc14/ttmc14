using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Xeno.Constructions.ResinTrap;

/// <summary>
/// Stores a refillable resin trap's acid, gas, or facehugger charge.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoResinTrapSystem))]
public sealed partial class MCXenoResinTrapComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public MCXenoResinTrapCharge Charge;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntProtoId? Payload;
}

[Serializable, NetSerializable]
public enum MCXenoResinTrapCharge : byte
{
    Empty,
    Hugger,
    WeakAcid,
    Acid,
    StrongAcid,
    AcidGas,
    NeuroGas,
}

[Serializable, NetSerializable]
public enum MCXenoResinTrapVisuals : byte
{
    Charge,
}

[Serializable, NetSerializable]
public enum MCXenoResinTrapLayer : byte
{
    Hole,
}
