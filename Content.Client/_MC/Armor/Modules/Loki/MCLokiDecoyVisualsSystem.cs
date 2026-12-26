using Content.Shared._MC.Armor.Modules.Features.Loki;
using Robust.Client.GameObjects;
using Robust.Shared.Timing;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client._MC.Armor.Modules.Loki;

public sealed class MCLokiDecoyVisualsSystem : EntitySystem
{
    [Dependency] private readonly SpriteSystem _sprite = null!;
    [Dependency] private readonly IGameTiming _timing = null!;

    /// <inheritdoc/>
    public override void FrameUpdate(float frameTime)
    {
        var now = _timing.CurTime;
        var decoys = EntityQueryEnumerator<MCLokiDecoyComponent, SpriteComponent>();
        while (decoys.MoveNext(out var uid, out var decoy, out var sprite))
        {
            if (!HasComp<MCLokiDecoyVisualsComponent>(uid))
            {
                if (decoy.Source is not { } source || !TryComp<SpriteComponent>(source, out var original))
                    continue;

                _sprite.CopySprite((source, original), (uid, sprite));
                _sprite.ClearPostShaders(sprite);
                _sprite.SetDrawDepth((uid, sprite), (int) DrawDepth.Mobs);
                AddComp<MCLokiDecoyVisualsComponent>(uid);
            }

            var alpha = now < decoy.FlickerUntil ? 0.45f : 1f;
            _sprite.SetColor((uid, sprite), Color.White.WithAlpha(alpha));
        }
    }
}
