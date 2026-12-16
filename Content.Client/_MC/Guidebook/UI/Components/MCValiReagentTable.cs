using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Client.Guidebook.Richtext;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._RMC14.Chemistry.Reagent;
using Content.Shared.Chemistry.Reagent;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client._MC.Guidebook.UI.Components;

/// <summary>
/// Compares the compatible reagents defined on a Vali module prototype.
/// </summary>
[UsedImplicitly]
public sealed class MCValiReagentTable : BoxContainer, IDocumentTag
{
    private const float ColumnWidth = 76;
    private const float SwatchSize = 10;

    private static readonly Color HeaderColor = Color.FromHex("#303C38");
    private static readonly Color OddRowColor = Color.FromHex("#202725");
    private static readonly Color EvenRowColor = Color.FromHex("#29312E");
    private static readonly Color PositiveColor = Color.FromHex("#9DE2AF");
    private static readonly Color NegativeColor = Color.FromHex("#FFA398");
    private static readonly Color MutedColor = Color.FromHex("#A4B2AF");
    private static readonly IComparer<string> ReagentNameComparer = Comparer<string>.Create(
        (left, right) => string.Compare(left, right, StringComparison.CurrentCultureIgnoreCase));

    private readonly ILocalizationManager _localization = IoCManager.Resolve<ILocalizationManager>();
    private readonly IPrototypeManager _prototypes = IoCManager.Resolve<IPrototypeManager>();
    private readonly IComponentFactory _components = IoCManager.Resolve<IComponentFactory>();
    private readonly RMCReagentSystem _reagents = IoCManager.Resolve<IEntityManager>().System<RMCReagentSystem>();

    /// <inheritdoc/>
    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        control = null;
        if (!args.TryGetValue("Entity", out var id) ||
            !_prototypes.TryIndex<EntityPrototype>(id, out var prototype) ||
            !prototype.TryGetComponent<MCModuleValiComponent>(out var vali, _components))
            return false;

        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        SeparationOverride = 0;
        BuildRows(vali);
        control = this;
        return true;
    }

    private void BuildRows(MCModuleValiComponent vali)
    {
        AddChild(ComparisonRow(HeaderColor,
            new Label { Text = Loc.GetString("mc-module-vali-column-reagent"), StyleClasses = { "LabelHeading" } },
            Header("mc-module-vali-column-dose"),
            Header("mc-module-vali-column-brute", "mc-module-vali-brute-hint"),
            Header("mc-module-vali-column-burn", "mc-module-vali-burn-hint"),
            Header("mc-module-vali-column-toxin", "mc-module-vali-toxin-hint"),
            Header("mc-module-vali-column-stamina", "mc-module-vali-stamina-hint"),
            Header("mc-module-vali-column-slowdown", "mc-module-vali-slowdown-hint")));

        var rows = vali.ReagentBonuses
            .Select(pair => (Bonus: pair.Value, Reagent: GetIdentity(pair.Key)))
            .OrderBy(row => row.Reagent.Name, ReagentNameComparer);
        var alternate = false;
        foreach (var (bonus, (name, color)) in rows)
        {
            AddChild(ComparisonRow(alternate ? OddRowColor : EvenRowColor,
                ReagentName(name, color),
                Cell(Volume(bonus.Minimum.Double())),
                Effect(bonus.Brute),
                Effect(bonus.Burn),
                Effect(bonus.Toxin, percent: false),
                Effect(bonus.Stamina),
                Effect(bonus.Slowdown, positiveIsHelpful: false)));
            alternate = !alternate;
        }
    }

    private (string Name, Color Color) GetIdentity(ProtoId<ReagentPrototype> id)
    {
        return _reagents.TryIndex(id, out var reagent)
            ? (reagent.LocalizedName, reagent.SubstanceColor)
            : (id.Id, MutedColor);
    }

    private static Control ReagentName(string name, Color color)
    {
        var group = new BoxContainer { HorizontalExpand = true, SeparationOverride = 8 };
        group.AddChild(new PanelContainer
        {
            MinWidth = SwatchSize,
            MinHeight = SwatchSize,
            VerticalAlignment = VAlignment.Center,
            PanelOverride = new StyleBoxFlat { BackgroundColor = color },
        });
        group.AddChild(new Label
        {
            Text = name,
            ClipText = true,
            HorizontalExpand = true,
            MouseFilter = MouseFilterMode.Pass,
            ToolTip = name,
            VerticalAlignment = VAlignment.Center,
        });
        return group;
    }

    private static PanelContainer ComparisonRow(Color background, Control name, params Control[] values)
    {
        var row = new BoxContainer { Margin = new Thickness(8, 5), SeparationOverride = 3 };
        name.HorizontalExpand = true;
        row.AddChild(name);
        foreach (var value in values)
        {
            row.AddChild(value);
        }

        var panel = new PanelContainer { PanelOverride = new StyleBoxFlat { BackgroundColor = background } };
        panel.AddChild(row);
        return panel;
    }

    private static Label Header(LocId key, LocId? hint = null)
    {
        var text = Loc.GetString(key);
        return Cell(text, tooltip: hint is { } detail ? Loc.GetString(detail) : text);
    }

    private static Label Cell(string text, Color? color = null, string? tooltip = null)
    {
        return new Label
        {
            Text = text,
            SetWidth = ColumnWidth,
            ClipText = true,
            Align = Label.AlignMode.Center,
            FontColorOverride = color,
            VerticalAlignment = VAlignment.Center,
            MouseFilter = tooltip is null ? MouseFilterMode.Ignore : MouseFilterMode.Pass,
            ToolTip = tooltip,
        };
    }

    private Label Effect(float value, bool percent = true, bool positiveIsHelpful = true)
    {
        var amount = Math.Round(percent ? value * 100d : value, 2);
        if (amount == 0)
            return Cell(Loc.GetString("mc-module-vali-effect-none"), MutedColor);

        var sign = amount > 0 ? "+" : "−";
        var text = Loc.GetString(percent ? "mc-module-vali-effect-percent" : "mc-module-vali-effect-units",
            ("sign", sign), ("amount", FormatAmount(Math.Abs(amount))));
        var helpful = (amount > 0) == positiveIsHelpful;
        return Cell(text, helpful ? PositiveColor : NegativeColor);
    }

    private string Volume(double amount) => Loc.GetString("mc-module-vali-volume", ("amount", FormatAmount(amount)));

    private string FormatAmount(double amount) => amount.ToString("0.##", _localization.DefaultCulture);
}
