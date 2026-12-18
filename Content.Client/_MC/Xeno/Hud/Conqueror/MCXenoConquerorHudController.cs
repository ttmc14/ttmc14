using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.Gameplay;
using Content.Shared._MC.Xeno.Abilities.King.Conqueror;
using Robust.Client.Player;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Timing;

namespace Content.Client._MC.Xeno.Hud.Conqueror;

/// <summary>
/// Presents the local Conqueror's server-confirmed combo in the active game viewport.
/// </summary>
public sealed class MCXenoConquerorHudController : UIController
{
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly IPlayerManager _player = null!;

    private MCXenoConquerorComboHud? _hud;

    /// <inheritdoc />
    public override void Initialize()
    {
        var gameplay = UIManager.GetUIController<GameplayStateLoadController>();
        gameplay.OnScreenLoad += OnScreenLoad;
        gameplay.OnScreenUnload += OnScreenUnload;
    }

    private void OnScreenLoad()
    {
        OnScreenUnload();
        if (UIManager.GetActiveUIWidgetOrNull<MainViewport>() is not { } viewport)
            return;

        _hud = new MCXenoConquerorComboHud();
        viewport.AddChild(_hud);
    }

    private void OnScreenUnload()
    {
        _hud?.Dispose();
        _hud = null;
    }

    /// <inheritdoc />
    public override void FrameUpdate(FrameEventArgs args)
    {
        if (_hud is null)
            return;

        if (!EntityManager.TryGetComponent<MCXenoConquerorComponent>(_player.LocalEntity, out var conqueror) ||
            !conqueror.WillEnabled || conqueror.ComboSequence.Length == 0 ||
            conqueror.ComboExpiresAt <= _timing.CurTime)
        {
            _hud.Visible = false;
            return;
        }

        _hud.ShowCombo(conqueror.ComboSequence, conqueror.ComboExpiresAt - _timing.CurTime);
        _hud.Visible = true;
    }
}
