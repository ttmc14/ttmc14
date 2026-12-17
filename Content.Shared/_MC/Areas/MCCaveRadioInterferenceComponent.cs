using Robust.Shared.GameStates;

namespace Content.Shared._MC.Areas;

/// <summary>
/// Configures radio interference for an underground area.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCAreasSystem))]
public sealed partial class MCCaveRadioInterferenceComponent : Component
{
    [DataField]
    public int Level = 1;
}
