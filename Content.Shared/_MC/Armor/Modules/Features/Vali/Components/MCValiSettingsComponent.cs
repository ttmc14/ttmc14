using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Armor.Modules.Features.Vali.Components;

/// <summary>
/// Stores Vali's injection synchronization and green-blood extraction settings.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCValiSettingsSystem))]
public sealed partial class MCValiSettingsComponent : Component
{
    [DataField]
    public bool SyncInjectionWithBoost = true;

    [DataField]
    public ProtoId<ReagentPrototype> ExtractionReagent = "MCVirilyth";

    [DataField(required: true)]
    public TimeSpan ExtractionTime;

    [DataField(required: true)]
    public FixedPoint2 ExtractionAmount;

    [ViewVariables(VVAccess.ReadWrite)]
    public DoAfterId? PendingExtraction;
}
