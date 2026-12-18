using Content.Shared._MC.Xeno.Abilities.King.Conqueror;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._MC.Xeno.Hud.Conqueror;

/// <summary>
/// Shows the current sequence and the time left to land another hit.
/// </summary>
internal sealed class MCXenoConquerorComboHud : PanelContainer
{
    private static readonly StyleBoxFlat EmptySlot = new(Color.FromHex("#251D30"));
    private static readonly StyleBoxFlat LightSlot = new(Color.FromHex("#4D3666"));
    private static readonly StyleBoxFlat HeavySlot = new(Color.FromHex("#67405D"));
    private static readonly StyleBoxFlat CountdownFill = new(Color.FromHex("#BB9CDE"));
    private static readonly StyleBoxFlat WarningFill = new(Color.FromHex("#F6C681"));

    private readonly PanelContainer[] _slots = new PanelContainer[MCXenoConquerorSystem.ComboLength];
    private readonly Label[] _hits = new Label[MCXenoConquerorSystem.ComboLength];
    private readonly Label _status;
    private readonly ProgressBar _window;

    private readonly string _light = Loc.GetString("mc-conqueror-hud-light");
    private readonly string _heavy = Loc.GetString("mc-conqueror-hud-heavy");
    private readonly string _completed = Loc.GetString("mc-conqueror-hud-completed");

    private string _sequence = string.Empty;
    private int _displayedTenths = -2;

    public MCXenoConquerorComboHud()
    {
        Name = "ConquerorComboHud";
        Visible = false;
        MouseFilter = MouseFilterMode.Ignore;
        HorizontalAlignment = HAlignment.Center;
        VerticalAlignment = VAlignment.Top;
        Margin = new Thickness(0, 72, 0, 0);
        PanelOverride = new StyleBoxFlat(Color.FromHex("#1B1522F2"))
        {
            BorderColor = Color.FromHex("#6A517D"),
            BorderThickness = new Thickness(1),
        };

        var content = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 6,
            Margin = new Thickness(9),
            MouseFilter = MouseFilterMode.Ignore,
        };
        AddChild(content);

        var header = new BoxContainer
        {
            SeparationOverride = 8,
            MouseFilter = MouseFilterMode.Ignore,
        };
        content.AddChild(header);
        header.AddChild(new Label
        {
            Text = Loc.GetString("mc-conqueror-hud-title"),
            FontColorOverride = Color.FromHex("#E2C8F4"),
            MouseFilter = MouseFilterMode.Ignore,
        });
        _status = new Label
        {
            HorizontalExpand = true,
            Align = Label.AlignMode.Right,
            MouseFilter = MouseFilterMode.Ignore,
        };
        header.AddChild(_status);

        var slots = new BoxContainer
        {
            SeparationOverride = 5,
            MouseFilter = MouseFilterMode.Ignore,
        };
        content.AddChild(slots);
        for (var i = 0; i < _slots.Length; i++)
        {
            _slots[i] = new PanelContainer
            {
                PanelOverride = EmptySlot,
                MinWidth = 57,
                MinHeight = 25,
                HorizontalExpand = true,
                MouseFilter = MouseFilterMode.Ignore,
            };
            _hits[i] = new Label
            {
                Text = "—",
                FontColorOverride = Color.FromHex("#A793B2"),
                Align = Label.AlignMode.Center,
                VerticalAlignment = VAlignment.Center,
                MouseFilter = MouseFilterMode.Ignore,
            };
            _slots[i].AddChild(_hits[i]);
            slots.AddChild(_slots[i]);
        }

        _window = new ProgressBar
        {
            MinHeight = 4,
            MaxValue = (float) MCXenoConquerorSystem.ComboWindow.TotalSeconds,
            BackgroundStyleBoxOverride = EmptySlot,
            ForegroundStyleBoxOverride = CountdownFill,
            MouseFilter = MouseFilterMode.Ignore,
        };
        content.AddChild(_window);
    }

    internal void ShowCombo(string sequence, TimeSpan remaining)
    {
        if (_sequence != sequence)
        {
            _sequence = sequence;
            for (var i = 0; i < _slots.Length; i++)
            {
                var hit = i < sequence.Length ? sequence[i] : '\0';
                (_hits[i].Text, _slots[i].PanelOverride, _hits[i].FontColorOverride) = hit switch
                {
                    'L' => (_light, LightSlot, Color.White),
                    'R' => (_heavy, HeavySlot, Color.White),
                    _ => ("—", EmptySlot, Color.FromHex("#A793B2")),
                };
            }
        }

        var complete = sequence.Length == _slots.Length;
        var seconds = Math.Min(_window.MaxValue, (float) remaining.TotalSeconds);
        var tenths = complete ? -1 : (int) MathF.Ceiling(seconds * 10);
        if (tenths != _displayedTenths)
        {
            _displayedTenths = tenths;
            _status.Text = complete
                ? _completed
                : Loc.GetString("mc-conqueror-hud-seconds", ("seconds", tenths / 10.0));
        }

        var warning = !complete && remaining <= MCXenoConquerorSystem.ComboWarning;
        var fill = warning ? WarningFill : CountdownFill;
        if (_window.ForegroundStyleBoxOverride != fill)
            _window.ForegroundStyleBoxOverride = fill;

        _status.FontColorOverride = fill.BackgroundColor;
        _window.Value = complete ? _window.MaxValue : seconds;
    }
}
