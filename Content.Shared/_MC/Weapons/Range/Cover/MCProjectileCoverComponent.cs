using Robust.Shared.GameStates;

namespace Content.Shared._MC.Weapons.Range.Cover;

/// <summary>
/// Configures how directional cover intercepts untargeted projectiles.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCProjectileCoverSystem))]
public sealed partial class MCProjectileCoverComponent : Component
{
    public const float FullHitChancePercent = 100f;

    [DataField, AutoNetworkedField]
    public float MinimumApproachSpeed = 0.0001f;

    [DataField, AutoNetworkedField]
    public int BulletClearanceTiles = 2;

    [DataField, AutoNetworkedField]
    public int OtherProjectileClearanceTiles = 1;

    [DataField, AutoNetworkedField]
    public float AccuracyPenaltyThreshold = 100f;

    [DataField, AutoNetworkedField]
    public float SniperOrIffInterceptionMultiplier = 0.8f;

    [DataField, AutoNetworkedField]
    public float BeyondAccurateRangeInterceptionMultiplier = 1.5f;
}
