using Content.Shared._MC.Valhalla;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Prototypes;

namespace Content.Client._MC.Valhalla;

/// <summary>
/// Presents the training characters offered by a Valhalla console.
/// </summary>
[UsedImplicitly]
public sealed partial class MCValhallaConsoleBui : BoundUserInterface
{
    [Dependency] private IPrototypeManager _prototypes = null!;

    private BoxContainer? _list;

    /// <summary>
    /// Creates the interface for the given training console.
    /// </summary>
    public MCValhallaConsoleBui(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        var window = this.CreateWindow<DefaultWindow>();
        window.Title = Loc.GetString("mc-valhalla-console-title");
        window.MinWidth = 490;
        window.MinHeight = 460;

        _list = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 4,
        };
        var scroll = new ScrollContainer { HScrollEnabled = false };
        scroll.AddChild(_list);
        window.Contents.AddChild(scroll);

        if (State is MCValhallaConsoleState state)
            UpdateState(state);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is not MCValhallaConsoleState options || _list is null)
            return;

        _list.RemoveAllChildren();
        _list.AddChild(new Label { Text = Loc.GetString("mc-valhalla-marines") });
        foreach (var role in options.Marines)
        {
            if (_prototypes.TryIndex(role, out var job))
                AddRow(job.LocalizedName, control => SendMessage(new MCValhallaSpawnMarineMessage(role, control)));
        }

        _list.AddChild(new Label { Text = Loc.GetString("mc-valhalla-xenos") });
        foreach (var caste in options.Xenos)
        {
            if (_prototypes.TryIndex(caste, out var xeno))
                AddRow(xeno.Name, control => SendMessage(new MCValhallaSpawnXenoMessage(caste, control)));
        }
    }

    private void AddRow(string name, Action<bool> spawn)
    {
        var row = new BoxContainer { SeparationOverride = 6 };
        row.AddChild(new Label { Text = name, HorizontalExpand = true });

        var spawnButton = new Button { Text = Loc.GetString("mc-valhalla-spawn-target") };
        spawnButton.OnPressed += _ => spawn(false);
        row.AddChild(spawnButton);

        var playButton = new Button { Text = Loc.GetString("mc-valhalla-play-as") };
        playButton.OnPressed += _ =>
        {
            spawn(true);
            Close();
        };
        row.AddChild(playButton);
        _list?.AddChild(row);
    }
}
