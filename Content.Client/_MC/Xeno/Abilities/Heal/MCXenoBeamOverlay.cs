using System.Numerics;
using Content.Shared._MC.Line;
using Content.Shared._MC.Xeno.Abilities.Drone.EssenceLink;
using Content.Shared._MC.Xeno.Abilities.Gorger.PsychicLink.Components;
using Content.Shared._MC.Xeno.Abilities.Gorger.Transfusion.Components;
using Content.Shared._MC.Xeno.Abilities.Heal.HealingInfusion.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Client._MC.Xeno.Abilities.Heal;

/// <summary>
/// Draws animated psychic and healing beams between the current world positions of their endpoints.
/// </summary>
public sealed partial class MCXenoBeamOverlay : Overlay
{
    private static readonly ResPath BeamPath = new("/Textures/_MC/Effects/Beams/blood.rsi");

    private static readonly SpriteSpecifier.Rsi Link = new(BeamPath, "blood_light");
    private static readonly SpriteSpecifier.Rsi Transfusion = new(BeamPath, "lichbeam");
    private static readonly SpriteSpecifier.Rsi Infusion = new(new ResPath("/Textures/_RMC14/Effects/beam.rsi"), "medbeam");

    [Dependency] private IEntityManager _entities = null!;
    [Dependency] private IGameTiming _timing = null!;

    private readonly MCBeamSystem _beams;
    private readonly MCXenoEssenceLinkSystem _essenceLinks;
    private readonly SpriteSystem _sprites;
    private readonly SharedTransformSystem _transform;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowEntities | OverlaySpace.WorldSpaceBelowFOV;

    /// <summary>
    /// Resolves the shared beam layout and client sprite renderer.
    /// </summary>
    public MCXenoBeamOverlay()
    {
        IoCManager.InjectDependencies(this);

        _beams = _entities.System<MCBeamSystem>();
        _essenceLinks = _entities.System<MCXenoEssenceLinkSystem>();
        _sprites = _entities.System<SpriteSystem>();
        _transform = _entities.System<SharedTransformSystem>();
    }

    /// <inheritdoc/>
    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.Space == OverlaySpace.WorldSpaceBelowEntities)
        {
            DrawEssenceLinks(args);
            return;
        }

        var links = _entities.EntityQueryEnumerator<MCXenoPsychicLinkComponent, TransformComponent>();
        while (links.MoveNext(out var link, out var origin))
            DrawBeam(args, origin, link.Target, link.Range, Link, Color.White);

        var infusions = _entities.EntityQueryEnumerator<MCXenoHealingInfusionBeamComponent, TransformComponent>();
        while (infusions.MoveNext(out var infusion, out var origin))
            DrawBeam(args, origin, infusion.Recipient, infusion.Range, Infusion, Color.White);

        // Lichbeam scrolls towards the top of each frame.
        var transfusions = _entities.EntityQueryEnumerator<MCXenoTransfusionComponent, TransformComponent>();
        while (transfusions.MoveNext(out var channel, out var origin))
            DrawBeam(args, origin, channel.Recipient, channel.Range, Transfusion, Color.White.WithAlpha(0.5f), Angle.FromDegrees(180));
    }

    private void DrawEssenceLinks(in OverlayDrawArgs args)
    {
        var essence = _entities.EntityQueryEnumerator<MCXenoEssenceLinkComponent, TransformComponent>();
        while (essence.MoveNext(out var uid, out var link, out var origin))
        {
            if (!link.InRange || link.Target is not { } target)
                continue;

            if (origin.MapID != args.MapId || !_essenceLinks.IsWithinTileRange(uid, target, link.Range))
                continue;

            var alpha = 1f / (MCXenoEssenceLinkComponent.MaxLevel + 1 - link.Level);
            DrawBeam(args, origin, target, float.PositiveInfinity, Infusion, Color.White.WithAlpha(alpha));
        }
    }

    private void DrawBeam(in OverlayDrawArgs args,
        TransformComponent origin,
        EntityUid? target,
        float range,
        SpriteSpecifier.Rsi icon,
        Color color,
        Angle spriteRotation = default)
    {
        if (origin.MapID != args.MapId ||
            !_entities.TryGetComponent<TransformComponent>(target, out var end)
            || end.MapID != args.MapId)
            return;

        var start = _transform.GetWorldPosition(origin);
        var finish = _transform.GetWorldPosition(end);

        if (!Box2.FromTwoPoints(start, finish).Enlarged(0.5f).Intersects(args.WorldAABB))
            return;

        if (!_beams.TryCreate(start, finish, range, out var beam))
            return;

        var angle = beam.Direction.ToWorldAngle() + spriteRotation;
        var texture = _sprites.GetFrame(icon, _timing.CurTime);

        for (var i = 0; i < beam.Count; i++)
        {
            var center = beam.GetCenter(i);
            var box = Box2.CenteredAround(center, new Vector2(1f, beam.Step));
            args.WorldHandle.DrawTextureRect(texture, new Box2Rotated(box, angle, center), color);
        }
    }
}
