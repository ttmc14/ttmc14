using Content.Server.Light.Components;
using Content.Server.Light.EntitySystems;
using Content.Shared._MC.Xeno.Abilities.King;
using Content.Shared.Light.Components;
using Robust.Shared.Timing;

namespace Content.Server._MC.Xeno.Abilities.King;

/// <summary>
/// Temporarily suppresses electrical light sources near Nightfall's caster.
/// </summary>
public sealed class MCXenoKingNightfallSystem : EntitySystem
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(10);
    private const float Radius = 12f;

    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly PoweredLightSystem _poweredLights = null!;
    [Dependency] private readonly SharedPointLightSystem _lights = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoKingNightfallEvent>(OnNightfall);
        SubscribeLocalEvent<MCXenoNightfallLightComponent, AttemptPointLightToggleEvent>(OnToggle);
    }

    private void OnNightfall(MCXenoKingNightfallEvent args)
    {
        var origin = _transform.GetMapCoordinates(args.King);
        foreach (var light in _lookup.GetEntitiesInRange<PoweredLightComponent>(origin, Radius))
            Suppress(light.Owner);

        foreach (var light in _lookup.GetEntitiesInRange<SlimPoweredLightComponent>(origin, Radius))
            Suppress(light.Owner);

        foreach (var light in _lookup.GetEntitiesInRange<HandheldLightComponent>(origin, Radius,
                     LookupFlags.All))
        {
            Suppress(light.Owner);
        }
    }

    private void Suppress(EntityUid uid)
    {
        if (!_lights.TryGetLight(uid, out var light))
            return;

        if (TryComp<MCXenoNightfallLightComponent>(uid, out var existing))
        {
            existing.ExpiresAt = _timing.CurTime + Duration;
            return;
        }

        _lights.SetEnabled(uid, false, light);
        var blackout = EnsureComp<MCXenoNightfallLightComponent>(uid);
        blackout.ExpiresAt = _timing.CurTime + Duration;
    }

    private static void OnToggle(Entity<MCXenoNightfallLightComponent> light, ref AttemptPointLightToggleEvent args)
    {
        if (args.Enabled)
            args.Cancelled = true;
    }

    private void RestoreLight(EntityUid uid)
    {
        if (TryComp<PoweredLightComponent>(uid, out var powered))
        {
            _poweredLights.SetState(uid, powered.On, powered);
            return;
        }

        if (TryComp<SlimPoweredLightComponent>(uid, out var slim))
        {
            _lights.SetEnabled(uid, slim.Enabled);
            return;
        }

        if (TryComp<HandheldLightComponent>(uid, out var handheld))
            _lights.SetEnabled(uid, handheld.Activated);
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<MCXenoNightfallLightComponent>();
        while (query.MoveNext(out var uid, out var blackout))
        {
            if (_timing.CurTime < blackout.ExpiresAt)
                continue;

            RemComp<MCXenoNightfallLightComponent>(uid);
            RestoreLight(uid);
        }
    }
}
