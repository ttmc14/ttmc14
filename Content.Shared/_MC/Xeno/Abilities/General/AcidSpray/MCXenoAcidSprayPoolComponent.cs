using Content.Shared.Chat.Prototypes;
using Content.Shared.Damage;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities.General.AcidSpray;

/// <summary>
/// Configures the damage, timing and movement effects of one tile of sprayed acid.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoAcidSpraySystem))]
public sealed partial class MCXenoAcidSprayPoolComponent : Component
{
    [DataField(required: true)]
    public DamageSpecifier ImpactDamage = new();

    [DataField(required: true)]
    public DamageSpecifier ResidualDamage = new();

    /// <summary>
    /// Emote played when the wave hits a character or a character steps into the pool and takes damage.
    /// </summary>
    [DataField]
    public ProtoId<EmotePrototype>? HitEmote;

    [DataField]
    public Color HitFlashColor = Color.Red;

    [DataField]
    public TimeSpan FreshDuration = TimeSpan.FromSeconds(0.5);

    [DataField]
    public TimeSpan ImpactHitInterval = TimeSpan.FromSeconds(2);

    [DataField]
    public TimeSpan ImpactParalyzeDuration = TimeSpan.FromSeconds(2);

    [DataField]
    public TimeSpan ResidualInterval = TimeSpan.FromSeconds(1);

    [DataField]
    public float ResidualSlowdown = 0.8f;

    [DataField]
    public TimeSpan ResidualSlowdownDuration = TimeSpan.FromSeconds(0.8);

    [DataField]
    public int MaxLifetimeJitterSeconds = 2;

    [DataField]
    public int LifetimeJitterStepsPerSecond = 10;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? Shooter;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan FreshUntil;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextTick;
}
