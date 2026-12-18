using Content.Shared.Actions;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities.Spitter.Globadier;

public sealed partial class MCXenoGlobadierPlaceMineActionEvent : InstantActionEvent
{
    [DataField(required: true)]
    public EntProtoId Mine;

    [DataField]
    public bool Gas;
}
