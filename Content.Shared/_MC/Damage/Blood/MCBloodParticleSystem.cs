using Content.Shared._MC.Particles;
using Content.Shared.Body.Events;
using Content.Shared.Damage;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Damage.Blood;

/// <summary>
/// Plays blood particles on injury and gibbing.
/// </summary>
public sealed class MCBloodParticleSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCParticleBloodComponent, DamageChangedEvent>(OnBloodDamage);
        SubscribeLocalEvent<MCParticleBloodComponent, BeingGibbedEvent>(OnGibbed);
    }

    private void OnBloodDamage(Entity<MCParticleBloodComponent> mob, ref DamageChangedEvent args)
    {
        if (_net.IsClient)
            return;

        if (args.DamageDelta is not { } delta || mob.Comp.NextSpray > _timing.CurTime)
            return;

        var brute = delta.GetBrute();
        if (brute < 5)
            return;

        mob.Comp.NextSpray = _timing.CurTime + TimeSpan.FromSeconds(0.12);
        var position = _transform.GetMapCoordinates(mob);
        var direction = Angle.FromDegrees(System.Random.Shared.NextSingle() * 360f);
        if (TryComp(args.Origin, out TransformComponent? attacker) && attacker.MapID == position.MapId)
        {
            var away = position.Position - _transform.GetWorldPosition(attacker);
            if (away.LengthSquared() > 0.01f)
            {
                direction = away.ToWorldAngle();
            }
        }

        var intensity = float.Clamp(brute / 20f, 0.5f, 2.5f);
        _particles.Play(mob.Comp.Spray, position, direction, mob.Comp.Color, intensity);
    }

    private void OnGibbed(Entity<MCParticleBloodComponent> mob, ref BeingGibbedEvent args)
    {
        if (_net.IsClient)
            return;

        _particles.Play(mob.Comp.GibMist, _transform.GetMapCoordinates(mob), tint: mob.Comp.Color);
    }
}
