using Content.Shared._MC.Particles;
using Content.Shared._MC.Weapon.Events;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Weapons.Ordnance;

/// <summary>
/// Schedules cosmetic effects during the flight of configured ammunition.
/// </summary>
public sealed class MCOrdnanceParticleSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;
    [Dependency] private readonly IGameTiming _timing = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCParticleOnApproachComponent, MCOrdnanceScheduledEvent>(OnOrdnanceScheduled);
    }

    private void OnOrdnanceScheduled(Entity<MCParticleOnApproachComponent> ammo, ref MCOrdnanceScheduledEvent args)
    {
        if (_net.IsClient)
            return;

        var flight = EnsureComp<MCParticleFlightComponent>(args.Flight);
        flight.Effect = ammo.Comp.Effect;
        flight.Target = args.Target;
        flight.PlayAt = args.ImpactAt - ammo.Comp.LeadTime;
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var flights = EntityQueryEnumerator<MCParticleFlightComponent>();
        while (flights.MoveNext(out var uid, out var flight))
        {
            if (flight.PlayAt is not { } playAt || _timing.CurTime < playAt)
                continue;

            flight.PlayAt = null;
            if (!TerminatingOrDeleted(flight.Target.EntityId))
            {
                _particles.Play(flight.Effect, flight.Target);
            }

            RemCompDeferred<MCParticleFlightComponent>(uid);
        }
    }
}
