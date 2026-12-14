using System.Numerics;
using Content.Shared._MC.Particles;
using Content.Shared._MC.Weapon.Events;
using Content.Shared._MC.Weapon.Laser.Events;
using Robust.Shared.Network;

namespace Content.Shared._MC.Weapons.Range.Effects;

/// <summary>
/// Plays effects for configured weapon discharges and laser beams.
/// </summary>
public sealed class MCWeaponParticleSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCParticleOnDischargeComponent, MCWeaponDischargedEvent>(OnWeaponDischarged);
        SubscribeLocalEvent<MCParticleOnLaserComponent, MCLaserFiredEvent>(OnLaserFired);
    }

    private void OnWeaponDischarged(Entity<MCParticleOnDischargeComponent> weapon, ref MCWeaponDischargedEvent args)
    {
        if (_net.IsClient)
            return;

        var origin = args.Origin.Offset(args.Direction.ToWorldVec() * weapon.Comp.ForwardOffset);
        _particles.Play(weapon.Comp.Effect, origin, args.Direction);
    }

    private void OnLaserFired(Entity<MCParticleOnLaserComponent> laser, ref MCLaserFiredEvent args)
    {
        if (_net.IsClient)
            return;

        var offset = Math.Min(0.48f, Vector2.Distance(args.Origin.Position, args.End.Position) * 0.5f);
        var muzzle = args.Origin.Offset(args.Direction * offset);
        _particles.Play(laser.Comp.Muzzle, muzzle, args.Direction.ToWorldAngle(), laser.Comp.Tint);
        if (!args.Hit)
            return;

        var impact = args.End.Offset(-args.Direction * Math.Min(0.06f, offset));
        _particles.Play(laser.Comp.Impact, impact, (-args.Direction).ToWorldAngle(), laser.Comp.Tint);
    }
}
