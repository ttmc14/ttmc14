namespace Content.Shared._RMC14.Mortar;

/// <summary>
/// Identifies compatible ammunition families. Legacy mortars only accept legacy shells.
/// </summary>
public enum MortarCaliber : byte
{
    Legacy,
    Knee,
    Standard,
    Howitzer,
    Rocket,
    Flare,
}
