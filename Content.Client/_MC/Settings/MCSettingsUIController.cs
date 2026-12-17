using JetBrains.Annotations;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.Console;

namespace Content.Client._MC.Settings;

[UsedImplicitly]
public sealed class MCSettingsUIController : UIController
{
    [Dependency] private readonly IConsoleHost _consoleHost = null!;

    private MCSettingsMenu? _window;

    /// <inheritdoc/>
    public override void Initialize()
    {
        const string command = "mc_options";
        _consoleHost.RegisterCommand(
            command,
            Loc.GetString("mc-cmd-options-desc"),
            command,
            (_, _, _) => ToggleWindow());
    }

    private void ToggleWindow()
    {
        if (_window is { IsOpen: true })
        {
            _window.Close();
            return;
        }

        if (_window is { Disposed: false })
        {
            _window.UpdateTabs();
        }
        else
        {
            _window = UIManager.CreateWindow<MCSettingsMenu>();
        }

        _window.OpenCentered();
    }
}
