using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Vehicle.Unmanned.Components;

/// <summary>
/// Makes the remote operator's IFF channels available to the vehicle and its mounted weapons.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCUnmannedIFFSystem))]
public sealed partial class MCUnmannedIFFComponent : Component
{
    [AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public HashSet<EntProtoId<IFFFactionComponent>> Factions = new();
}
