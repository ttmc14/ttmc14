using Content.Shared._MC.Damage;
using Content.Shared._MC.Particles;
using Content.Shared._MC.Particles.Prototypes;
using Content.Shared.Damage;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Vehicle.Damage;

/// <summary>
/// Controls smoke emitters according to vehicle damage.
/// </summary>
public sealed class MCVehicleDamageParticleSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCParticleVehicleDamageComponent, MapInitEvent>(OnVehicleInit);
        SubscribeLocalEvent<MCParticleVehicleDamageComponent, DamageChangedEvent>(OnVehicleDamage);
    }

    private void OnVehicleInit(Entity<MCParticleVehicleDamageComponent> vehicle, ref MapInitEvent args)
    {
        if (_net.IsClient)
            return;

        if (TryComp(vehicle, out DamageableComponent? damageable))
        {
            UpdateVehicleSmoke(vehicle, damageable);
        }
    }

    private void OnVehicleDamage(Entity<MCParticleVehicleDamageComponent> vehicle, ref DamageChangedEvent args)
    {
        if (_net.IsClient)
            return;

        UpdateVehicleSmoke(vehicle, args.Damageable);
    }

    private void UpdateVehicleSmoke(Entity<MCParticleVehicleDamageComponent> vehicle, DamageableComponent damageable)
    {
        if (vehicle.Comp.MaximumDamage <= 0f || TerminatingOrDeleted(vehicle))
            return;

        var ratio = damageable.Damage.GetMCStructuralDamage() / vehicle.Comp.MaximumDamage;
        ProtoId<MCParticleEffectPrototype>? effect = ratio switch
        {
            _ when ratio >= vehicle.Comp.HeavyThreshold => vehicle.Comp.HeavySmoke,
            _ when ratio >= vehicle.Comp.LightThreshold => vehicle.Comp.LightSmoke,
            _ => (ProtoId<MCParticleEffectPrototype>?) null,
        };

        _particles.SetEmitter(vehicle, effect);
    }
}
