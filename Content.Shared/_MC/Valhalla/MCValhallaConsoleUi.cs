using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Valhalla;

[Serializable, NetSerializable]
public enum MCValhallaConsoleUi : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class MCValhallaConsoleState(
    List<ProtoId<JobPrototype>> marines,
    List<EntProtoId> xenos) : BoundUserInterfaceState
{
    public readonly List<ProtoId<JobPrototype>> Marines = marines;
    public readonly List<EntProtoId> Xenos = xenos;
}

[Serializable, NetSerializable]
public sealed class MCValhallaSpawnMarineMessage(ProtoId<JobPrototype> role, bool control) : BoundUserInterfaceMessage
{
    public readonly ProtoId<JobPrototype> Role = role;
    public readonly bool Control = control;
}

[Serializable, NetSerializable]
public sealed class MCValhallaSpawnXenoMessage(EntProtoId caste, bool control) : BoundUserInterfaceMessage
{
    public readonly EntProtoId Caste = caste;
    public readonly bool Control = control;
}
