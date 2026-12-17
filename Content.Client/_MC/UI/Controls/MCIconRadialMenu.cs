using System.Numerics;
using Content.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._MC.UI.Controls;

/// <summary>
/// Radial menu with the circular icon buttons used by the harvester reagent selector.
/// </summary>
public sealed class MCIconRadialMenu : RadialMenu
{
    private static readonly Vector2 ButtonSize = new(64, 64);
    private static readonly Vector2 IconScale = new(2, 2);
    private readonly RadialContainer _options = new();

    /// <summary>
    /// Creates a radial menu with the standard circular close button.
    /// </summary>
    public MCIconRadialMenu()
    {
        CloseButtonStyleClass = "RadialMenuCloseButton";
        ContextualButton.EnableAllKeybinds = false;
        MenuOuterAreaButton.EnableAllKeybinds = false;
        VerticalExpand = true;
        HorizontalExpand = true;
        AddChild(_options);
    }

    internal void ClearIcons() => _options.RemoveAllChildren();

    internal RadialMenuTextureButton AddIcon(Texture icon, string? tooltip = null)
    {
        var button = new RadialMenuTextureButton
        {
            StyleClasses = { "RadialMenuButton" },
            SetSize = ButtonSize,
            ToolTip = tooltip,
            EnableAllKeybinds = false,
        };
        button.AddChild(new TextureRect
        {
            VerticalAlignment = VAlignment.Center,
            HorizontalAlignment = HAlignment.Center,
            Texture = icon,
            TextureScale = IconScale,
        });
        _options.AddChild(button);
        return button;
    }
}
