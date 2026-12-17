using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Core.Components;

/// <summary>
/// Defines the protection and additional slowdown of clothing fitted with an Equalizer.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCArmorSystem))]
public sealed partial class MCModuleEqualizerComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public MCArmorDefinition SoftArmor;

    [DataField, AutoNetworkedField]
    public float SpeedModifier = 1f;
}
