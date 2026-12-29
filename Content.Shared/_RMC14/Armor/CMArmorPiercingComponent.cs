using Robust.Shared.GameStates;

namespace Content.Shared._RMC14.Armor;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(CMArmorSystem))]
public sealed partial class CMArmorPiercingComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Amount;

    /// <summary>
    /// Additional armor points ignored when the damage recipient is a xenomorph.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int XenoBonus;
}
