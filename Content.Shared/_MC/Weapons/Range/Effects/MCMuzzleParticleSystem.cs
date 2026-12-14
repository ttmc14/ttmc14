using Content.Shared._MC.Particles;
using Content.Shared._MC.Weapons.Range.Effects.Events;
using Robust.Shared.Network;

namespace Content.Shared._MC.Weapons.Range.Effects;

/// <summary>
/// Replaces a weapon's default flash when its muzzle particles can play.
/// </summary>
public sealed class MCMuzzleParticleSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCParticleOnMuzzleComponent, GunMuzzleFlashRenderEvent>(OnMuzzleFlash);
    }

    private void OnMuzzleFlash(Entity<MCParticleOnMuzzleComponent> weapon, ref GunMuzzleFlashRenderEvent args)
    {
        if (_net.IsServer || args.Handled)
            return;

        args.Handled = _particles.TryPlayLocal(weapon.Comp.Effect, args.Position, args.Direction);
    }
}
