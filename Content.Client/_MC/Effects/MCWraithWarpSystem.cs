using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;

namespace Content.Client._MC.Effects;

public sealed class MCWraithWarpSystem : EntitySystem
{
    private const string PostShaderId = "mc-wraith-warp";
    private static readonly ProtoId<ShaderPrototype> WarpShader = "MCWraithWarp";

    [Dependency] private readonly IPrototypeManager _prototypes = null!;
    [Dependency] private readonly SpriteSystem _sprites = null!;

    private ShaderInstance _shader = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<MCWraithWarpComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<MCWraithWarpComponent, ComponentShutdown>(OnShutdown);

        // Clyde updates SCREEN_TEXTURE for each draw, so the shared instance must be mutable.
        _shader = _prototypes.Index(WarpShader).InstanceUnique();
    }

    /// <inheritdoc/>
    public override void Shutdown()
    {
        _shader.Dispose();
        base.Shutdown();
    }

    private void OnStartup(Entity<MCWraithWarpComponent> ent, ref ComponentStartup args)
    {
        ent.Comp.Duration = Comp<TimedDespawnComponent>(ent).Lifetime;
        _sprites.SetPostShader(ent.Owner, new SpriteComponent.PostShaderArgs(PostShaderId, _shader)
        {
            GetScreenTexture = true,
        });
    }

    private void OnShutdown(Entity<MCWraithWarpComponent> ent, ref ComponentShutdown args)
    {
        _sprites.RemovePostShader(ent.Owner, PostShaderId);
    }

    /// <inheritdoc/>
    public override void FrameUpdate(float frameTime)
    {
        var query = EntityQueryEnumerator<MCWraithWarpComponent, TimedDespawnComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var warp, out var despawn, out var sprite))
        {
            var remaining = Math.Clamp(despawn.Lifetime / warp.Duration, 0f, 1f);
            _sprites.SetScale((uid, sprite), new Vector2(0.1f + 0.9f * remaining));
        }
    }
}
