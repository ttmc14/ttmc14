using System.Numerics;
using Content.Shared._RMC14.CameraShake;
using Content.Shared.Stunnable;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;

namespace Content.Shared._MC.Xeno.Abilities.Shrike.UnrelentingForce;

public sealed partial class MCXenoUnrelentingForceSystem : MCXenoAbilitySystem
{
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private SharedTransformSystem _transform = null!;
    [Dependency] private RMCCameraShakeSystem _rmcCameraShake = null!;
    [Dependency] private SharedStunSystem _stun = null!;
    [Dependency] private MCXenoDirectionalKnockbackSystem _knockback = null!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<MCXenoUnrelentingForceComponent> entity, ref MCXenoUnrelentingForceActionEvent args)
    {
        if (args.Handled)
            return;

        var origin = _transform.GetMapCoordinates(entity);
        var target = _transform.ToMapCoordinates(args.Target);
        var delta = target.Position - origin.Position;
        if (origin.MapId != target.MapId || delta == Vector2.Zero || !TryUseAction(entity, args.Action))
            return;

        args.Handled = true;

        _knockback.Apply(entity, delta, entity.Comp.ThrowSpeed, ApplyScreamEffects);

        _audio.PlayPredicted(new SoundCollectionSpecifier("XenoRoar"), entity, entity);
        _audio.PlayPredicted(new SoundPathSpecifier("/Audio/_MC/Effects/alien_claw_block.ogg"), entity, entity);
    }

    private void ApplyScreamEffects(EntityUid uid, bool canKnockback)
    {
        MCFlammable.AdjustFireStacks(uid, -10);
        if (!canKnockback)
            return;

        if (!Targets.IsVehicle(uid))
            _stun.TryParalyze(uid, TimeSpan.FromSeconds(2), true);
        _rmcCameraShake.ShakeCamera(uid, 2, 1);
    }
}
