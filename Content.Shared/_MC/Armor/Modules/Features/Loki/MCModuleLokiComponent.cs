using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Armor.Modules.Features.Loki;

/// <summary>
/// Projects moving decoys and briefly cloaks the module's wearer.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCModuleLokiSystem))]
public sealed partial class MCModuleLokiComponent : Component
{
    [DataField]
    public EntProtoId Decoy = "MCLokiDecoy";

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(4);

    [DataField]
    public int DecoyCount = 3;
}
