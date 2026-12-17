using System.Numerics;
using Content.Shared._MC.Xeno.Abilities.Runner.Pounce.Effect;
using Robust.Client.GameObjects;

namespace Content.Client._MC.Xeno.Abilities.Runner.Pounce.Effect;

public sealed class MCPounceVisualizerSystem : MCVisualizerSystem<MCPounceVisualizerComponent>
{
    protected override void OnAppearanceChange(Entity<MCPounceVisualizerComponent> entity, ref AppearanceChangeEvent args)
    {
        if (args.Sprite is null ||
            !AppearanceSystem.TryGetData<Vector2>(entity, MCPounceVisuals.Scale, out var scale, args.Component))
            return;

        SpriteSystem.SetScale((entity.Owner, args.Sprite), scale);
    }
}
