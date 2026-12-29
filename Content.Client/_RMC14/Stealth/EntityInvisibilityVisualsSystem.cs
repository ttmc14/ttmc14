using Content.Shared._RMC14.Stealth;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Analyzers;
using Robust.Shared.Prototypes;

namespace Content.Client._RMC14.Stealth;

public sealed partial class EntityInvisibilityVisualsSystem : EntitySystem
{
    private const string PostShaderId = "RMCInvisible";
    private static readonly ProtoId<ShaderPrototype> Shader = "RMCInvisible";

    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private SpriteSystem _sprites = default!;

    [SubscribeLocalEvent]
    private void OnVisualStartup(Entity<EntityTurnInvisibleComponent> ent, ref ComponentStartup args) => SetShader(ent);

    [SubscribeLocalEvent]
    private void OnInvisibilityStartup(Entity<EntityActiveInvisibleComponent> ent, ref ComponentStartup args) =>
        SetShader(ent);

    [SubscribeLocalEvent]
    private void OnVisualShutdown(Entity<EntityTurnInvisibleComponent> ent, ref ComponentShutdown args) =>
        RemoveShader(ent);

    [SubscribeLocalEvent]
    private void OnInvisibilityShutdown(Entity<EntityActiveInvisibleComponent> ent, ref ComponentShutdown args) =>
        RemoveShader(ent);

    private void SetShader(EntityUid uid)
    {
        if (!HasComp<EntityTurnInvisibleComponent>(uid) ||
            !TryComp<EntityActiveInvisibleComponent>(uid, out var invisible) ||
            !TryComp<SpriteComponent>(uid, out var sprite))
            return;

        if (_sprites.TryGetPostShader(sprite, PostShaderId, out var entry))
        {
            entry.Shader.SetParameter("visibility", invisible.Opacity);
            return;
        }

        var shader = _prototypes.Index(Shader).InstanceUnique();
        shader.SetParameter("visibility", invisible.Opacity);
        _sprites.SetPostShader(sprite, new SpriteComponent.PostShaderArgs(PostShaderId, shader));
    }

    private void RemoveShader(EntityUid uid)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite) ||
            !_sprites.TryGetPostShader(sprite, PostShaderId, out var entry))
            return;

        _sprites.RemovePostShader(sprite, PostShaderId);
        entry.Shader.Dispose();
    }

    /// <inheritdoc/>
    public override void FrameUpdate(float frameTime)
    {
        var query = EntityQueryEnumerator<EntityActiveInvisibleComponent, EntityTurnInvisibleComponent>();
        while (query.MoveNext(out var uid, out _, out _))
            SetShader(uid);
    }
}
