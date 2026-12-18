using System;
using System.Numerics;
using Content.Client.CombatMode;
using Content.Client.UserInterface.Systems.Actions;
using Content.Shared._MC.Xeno.Abilities.Boiler.Bombard.Components;
using Content.Shared._MC.Xeno.Abilities.Boiler.Bombard.Events.Actions;
using Content.Shared._MC.Xeno.Abilities.Forger.Fireball;
using Content.Shared._MC.Xeno.Abilities.Forger.Whirlwind.Components;
using Content.Shared._MC.Xeno.Abilities.Forger.Whirlwind.Events;
using Content.Shared._MC.Xeno.Abilities.General.ScatterSpit;
using Content.Shared._MC.Xeno.Abilities.General.SpitOnce;
using Content.Shared._MC.Xeno.Abilities.Runner.Pounce;
using Content.Shared._MC.Xeno.Abilities.Warlock.Blast;
using Content.Shared._MC.Xeno.Abilities.Warlock.PsyCrush;
using Content.Shared._MC.Xeno.Abilities.Wraith.Banish;
using Content.Shared._MC.Xeno.Abilities.Wraith.Blink;
using Content.Shared._MC.Xeno.Abilities.Wraith.Rewind;
using Content.Shared._MC.Xeno.Plasma.Components;
using Content.Shared._MC.Xeno.Projectiles;
using Content.Shared._MC.Xeno.Spit;
using Content.Shared._RMC14.CCVar;
using Content.Shared._RMC14.Projectiles;
using Content.Shared.Actions.Components;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Client._MC.Xeno.Abilities;

/// <summary>
/// Shows reach, aim direction and impact area for the local xeno below the field of view mask.
/// </summary>
public sealed class MCXenoAbilityPreviewOverlay : Overlay
{
    private static readonly Color ReachColor = new(0.55f, 0.88f, 0.92f, 0.65f);
    private static readonly Color ShotColor = new(0.62f, 0.93f, 0.34f, 0.9f);
    private static readonly Color JumpColor = new(1f, 0.75f, 0.3f, 0.9f);
    private static readonly Color InvalidColor = new(1f, 0.3f, 0.25f, 0.9f);

    [Dependency] private readonly IConfigurationManager _config = default!;
    [Dependency] private readonly IComponentFactory _factory = default!;
    [Dependency] private readonly IEntityManager _entities = default!;
    [Dependency] private readonly IEyeManager _eye = default!;
    [Dependency] private readonly IInputManager _input = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly IUserInterfaceManager _ui = default!;

    private readonly CombatModeSystem _combatMode;
    private readonly MCXenoBlastSystem _blast;
    private readonly SharedTransformSystem _transform;

    /// <inheritdoc/>
    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV;

    /// <summary>
    /// Resolves the local view and the transform system used to project the cursor.
    /// </summary>
    public MCXenoAbilityPreviewOverlay()
    {
        IoCManager.InjectDependencies(this);
        _combatMode = _entities.System<CombatModeSystem>();
        _blast = _entities.System<MCXenoBlastSystem>();
        _transform = _entities.System<SharedTransformSystem>();
    }

    /// <inheritdoc/>
    protected override void Draw(in OverlayDrawArgs args)
    {
        if (!_config.GetCVar(RMCCVars.RMCXenoAbilityPreviews) ||
            _player.LocalEntity is not { } player ||
            !_entities.HasComponent<MCXenoPlasmaComponent>(player))
        {
            return;
        }

        var target = _eye.PixelToMap(_input.MouseScreenPosition);
        var origin = _transform.GetMapCoordinates(player);
        if (target.MapId == MapId.Nullspace || target.MapId != args.MapId || target.MapId != origin.MapId)
            return;

        var action = _ui.GetUIController<ActionUIController>().SelectingTargetFor;
        var preview = GetPreview(player, action, target);
        if (preview.Range <= 0)
            return;

        DrawAim(args.WorldHandle, origin.Position, target.Position, preview);
    }

    /// <summary>
    /// Resolves targeting geometry for the selected action or the active spit toggle.
    /// </summary>
    /// <returns>The aim preview, or an empty preview if targeting is unavailable.</returns>
    public Preview GetPreview(EntityUid player, EntityUid? action, MapCoordinates cursor)
    {
        // A selected ability takes priority over the persistent spit toggle.
        if (action is not { } id)
        {
            if (_combatMode.IsInCombatMode(player) &&
                _entities.TryGetComponent<MCXenoSpitComponent>(player, out var spit) &&
                spit.Enabled && spit.ProjectileId is { } projectile)
            {
                return GetShot(projectile);
            }

            return default;
        }

        if (!_entities.TryGetComponent<TargetActionComponent>(id, out var target))
            return default;

        if (!_entities.TryGetComponent<WorldTargetActionComponent>(id, out var world))
        {
            _entities.TryGetComponent<EntityTargetActionComponent>(id, out var entity);
            var range = entity?.Event switch
            {
                MCXenoBanishActionEvent when _entities.TryGetComponent<MCXenoBanishComponent>(player, out var banish)
                    => banish.Range,
                MCXenoRewindActionEvent when _entities.TryGetComponent<MCXenoRewindComponent>(player, out var rewind)
                    => rewind.Range,
                _ => target.Range,
            };
            return new Preview(range, ReachColor);
        }

        switch (world.Event)
        {
            case MCXenoPounceActionEvent when _entities.TryGetComponent<MCXenoPounceComponent>(player, out var pounce):
                return new Preview(pounce.MaxDistance, JumpColor);
            case MCXenoBlinkActionEvent when _entities.TryGetComponent<MCXenoBlinkComponent>(player, out var blink):
                return new Preview(blink.Range, JumpColor);
            case MCXenoSpitOnceActionEvent once:
                return GetShot(once.ProjectileId, once.Range);
            case MCXenoScatterSpitActionEvent
                when _entities.TryGetComponent<MCXenoScatterSpitComponent>(player, out var scatter):
                // ApplyDeviation adds equal-length vectors, halving the sampled half-angle.
                return GetShot(scatter.ProjectileId) with { Spread = scatter.MaxDeviation / 4 };
            case MCXenoFireballActionEvent
                when _entities.TryGetComponent<MCXenoFireballComponent>(player, out var fireball):
                return GetShot(fireball.ProjectileId);
            case MCXenoWhirlwindActionEvent
                when _entities.TryGetComponent<MCXenoWhirlwindComponent>(player, out var whirlwind) &&
                     _prototypes.TryIndex(whirlwind.ProjectileId, out var proto) &&
                     proto.TryComp<MCXenoWhirlwindProjectileComponent>(out var vortex, _factory):
                return new Preview(vortex.MaxRange, ShotColor, FullRange: true);
            case MCXenoBombardLaunchActionEvent
                when _entities.TryGetComponent<MCXenoBombardComponent>(player, out var bombard):
                return new Preview(target.Range, ShotColor, Minimum: bombard.MinDistance ?? 0);
            case MCXenoBlastActionEvent when _entities.TryGetComponent<MCXenoBlastComponent>(player, out var blast):
                if (!_blast.TryGetImpact((player, blast), _transform.ToCoordinates(cursor), out _, out var impact))
                    return default;

                return new Preview(blast.Range, ReachColor, Radius: blast.EffectRange, Impact: impact.Position);
            case MCXenoPsyCrushActionEvent
                when _entities.TryGetComponent<MCXenoPsyCrushComponent>(player, out var crush):
                return new Preview(crush.Range, ReachColor);
            default:
                return default;
        }
    }

    private Preview GetShot(EntProtoId projectile, float? limit = null)
    {
        if (!_prototypes.TryIndex(projectile, out var proto))
            return default;

        var range = limit ?? float.PositiveInfinity;
        if (proto.TryComp<ProjectileMaxRangeComponent>(out var max, _factory))
        {
            range = MathF.Min(range, max.Max);
        }

        if (!float.IsFinite(range))
            return default;

        var stopsAtCursor = proto.TryComp<MCXenoProjectileTargetingTurfComponent>(out _, _factory);
        return new Preview(range, ShotColor, FullRange: !stopsAtCursor);
    }

    private static void DrawAim(DrawingHandleWorld handle, Vector2 origin, Vector2 cursor, Preview preview)
    {
        handle.DrawCircle(origin, preview.Range, ReachColor, false);
        if (preview.Minimum > 0)
        {
            handle.DrawCircle(origin, preview.Minimum, InvalidColor, false);
        }

        var delta = cursor - origin;
        var distance = delta.Length();
        if (distance < 0.001f)
            return;

        var length = preview.FullRange ? preview.Range : MathF.Min(distance, preview.Range);
        var path = delta * (length / distance);
        var end = preview.Impact ?? origin + path;
        var valid = distance >= preview.Minimum && distance <= preview.Range;
        var color = valid ? preview.Color : InvalidColor;

        handle.DrawLine(origin, end, color);
        if (preview.Spread != Angle.Zero)
        {
            handle.DrawLine(origin, origin + preview.Spread.RotateVec(path), color);
            handle.DrawLine(origin, origin + (-preview.Spread).RotateVec(path), color);
        }

        if (preview.Radius > 0)
        {
            handle.DrawCircle(end, preview.Radius, color.WithAlpha(0.12f));
            handle.DrawCircle(end, preview.Radius, color, false);
        }

        handle.DrawCircle(end, 0.16f, color, false);
        handle.DrawCircle(end, 0.055f, color);
        if (!valid)
        {
            handle.DrawCircle(cursor, 0.2f, InvalidColor, false);
        }
    }

    /// <summary>
    /// Describes the reach, spread and optional collision point of a targeted ability.
    /// </summary>
    public readonly record struct Preview(
        float Range,
        Color Color,
        float Minimum = 0,
        float Radius = 0,
        bool FullRange = false,
        Angle Spread = default,
        Vector2? Impact = null);
}
