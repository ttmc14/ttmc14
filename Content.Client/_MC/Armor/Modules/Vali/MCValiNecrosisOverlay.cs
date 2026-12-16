using System.Numerics;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared.CCVar;
using Content.Shared.Mobs.Systems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._MC.Armor.Modules.Vali;

/// <summary>
/// Draws the animated necrosis warning over the local wearer's game viewport.
/// </summary>
public sealed class MCValiNecrosisOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> ShaderId = "MCValiNecrosis";
    private const float FadeInSeconds = 0.35f;
    private static readonly TimeSpan FadeDuration = TimeSpan.FromSeconds(1);

    private readonly IConfigurationManager _configuration = IoCManager.Resolve<IConfigurationManager>();
    private readonly IEntityManager _entities = IoCManager.Resolve<IEntityManager>();
    private readonly IPlayerManager _player = IoCManager.Resolve<IPlayerManager>();
    private readonly IGameTiming _timing = IoCManager.Resolve<IGameTiming>();
    private readonly MobStateSystem _mobState;
    private readonly ShaderInstance _shader;

    private (EntityUid Wearer, TimeSpan StartedAt, TimeSpan FadeEndsAt)? _fade;

    /// <inheritdoc/>
    public override OverlaySpace Space => OverlaySpace.ScreenSpace;

    /// <summary>
    /// Creates the local Vali necrosis overlay.
    /// </summary>
    public MCValiNecrosisOverlay()
    {
        _mobState = _entities.System<MobStateSystem>();
        _shader = IoCManager.Resolve<IPrototypeManager>().Index(ShaderId).InstanceUnique();
    }

    internal void StartFade(EntityUid wearer, TimeSpan startedAt)
    {
        if (_player.LocalEntity == wearer)
        {
            _fade = (wearer, startedAt, _timing.RealTime + FadeDuration);
        }
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (_player.LocalEntity is not { } wearer)
            return;

        _entities.TryGetComponent<MCValiNecrosisEffectComponent>(wearer, out var effect);
        if ((effect is null && _fade is null) || !_entities.TryGetComponent<EyeComponent>(wearer, out var eye) ||
            args.Viewport.Eye != eye.Eye)
            return;

        if (_mobState.IsDead(wearer))
        {
            _fade = null;
            return;
        }

        var alpha = 1f;
        TimeSpan startedAt;
        if (effect is not null)
        {
            startedAt = effect.StartedAt;
            _fade = null;
        }
        else
        {
            var time = _timing.RealTime;
            if (_fade is not { } fade || fade.Wearer != wearer || time >= fade.FadeEndsAt)
            {
                _fade = null;
                return;
            }

            startedAt = fade.StartedAt;
            alpha = (float) ((fade.FadeEndsAt - time) / FadeDuration);
        }

        var bounds = args.ViewportBounds;
        var shortSide = Math.Min(bounds.Width, bounds.Height);
        if (shortSide <= 0)
            return;

        var elapsed = Math.Max(0f, (float) (_timing.CurTime - startedAt).TotalSeconds);
        var reducedMotion = _configuration.GetCVar(CCVars.ReducedMotion);
        _shader.SetParameter("motionTime", reducedMotion ? 0f : elapsed);
        _shader.SetParameter("opacity", alpha * Math.Min(1f, elapsed / FadeInSeconds));
        _shader.SetParameter("viewportScale", new Vector2(bounds.Width, bounds.Height) / shortSide);

        var handle = args.ScreenHandle;
        handle.UseShader(_shader);
        handle.DrawRect(bounds, Color.White);
        handle.UseShader(null);
    }

    protected override void DisposeBehavior()
    {
        _shader.Dispose();
        base.DisposeBehavior();
    }
}
