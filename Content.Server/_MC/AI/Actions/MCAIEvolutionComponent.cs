using Robust.Shared.Prototypes;

namespace Content.Server._MC.AI.Actions;

/// <summary>
/// Reserves the selected caste while an autonomous evolution is in progress.
/// </summary>
[RegisterComponent]
[Access(typeof(MCAIActionEvolveSystem))]
public sealed partial class MCAIEvolutionComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public EntProtoId Caste;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntProtoId Variant;
}
