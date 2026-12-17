using System.Numerics;
using Content.Shared._MC.ASRS.Components;
using Robust.Client.ComponentTrees;
using Robust.Client.GameObjects;
using Robust.Shared.Timing;

namespace Content.Client._MC.ASRS;

public sealed class MCASRSDropAnimationSystem : EntitySystem
{
    private const float StartHeight = 5f;

    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly SpriteSystem _sprites = null!;
    [Dependency] private readonly SpriteTreeSystem _spriteTree = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        UpdatesBefore.Add(typeof(SpriteTreeSystem));

        SubscribeLocalEvent<MCASRSDropAnimationComponent, AfterAutoHandleStateEvent>(OnState);
    }

    /// <inheritdoc/>
    public override void FrameUpdate(float frameTime)
    {
        var query = EntityQueryEnumerator<MCASRSDropAnimationComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var animation, out var sprite))
            UpdateOffset((uid, sprite), animation);
    }

    private void OnState(Entity<MCASRSDropAnimationComponent> entity, ref AfterAutoHandleStateEvent args)
    {
        if (TryComp<SpriteComponent>(entity, out var sprite))
            UpdateOffset((entity, sprite), entity.Comp);
    }

    private void UpdateOffset(Entity<SpriteComponent> sprite, MCASRSDropAnimationComponent animation)
    {
        var remaining = (animation.LandingTime - _timing.CurTime) / MCASRSDropAnimationComponent.Duration;
        var heightFraction = float.Clamp((float) remaining, 0f, 1f);
        var sway = 0.12f * float.Sin(MathF.Tau * heightFraction);

        _sprites.SetOffset(sprite.AsNullable(), new Vector2(sway, StartHeight * heightFraction));
        _spriteTree.QueueTreeUpdate(sprite);
    }
}
