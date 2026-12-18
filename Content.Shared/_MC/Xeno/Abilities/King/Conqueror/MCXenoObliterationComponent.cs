using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared._MC.Xeno.Abilities.King.Conqueror;

/// <summary>
/// Stores the expanding Obliteration charge and the victims of its follow-up strikes.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoObliterationSystem))]
public sealed partial class MCXenoObliterationComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool Charging;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool Striking;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan Started;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextStrike;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Action;

    [ViewVariables(VVAccess.ReadWrite)]
    public int? PreviousPlasmaRegenLimit;

    [ViewVariables(VVAccess.ReadWrite)]
    public MapId Map;

    [ViewVariables(VVAccess.ReadWrite)]
    public Queue<EntityUid> Targets = [];
}
