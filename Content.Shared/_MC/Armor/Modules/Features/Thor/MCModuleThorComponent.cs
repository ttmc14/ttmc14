using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Features.Thor;

/// <summary>
/// Lets the wearer lock the armor and temporarily prevent damage.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCModuleThorSystem))]
public sealed partial class MCModuleThorComponent : Component
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(6);
}
