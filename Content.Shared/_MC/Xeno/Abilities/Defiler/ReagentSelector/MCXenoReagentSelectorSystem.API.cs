using Content.Shared.Chemistry.EntitySystems;
using Content.Shared._MC.Chemistry.Systems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities.Defiler.ReagentSelector;

public sealed partial class MCXenoReagentSelectorSystem
{
    [Dependency] private readonly SharedSolutionContainerSystem _solutionContainer = null!;
    [Dependency] private readonly MCReagentInjectionSystem _injection = null!;

    public EntProtoId? GetSmoke(Entity<MCXenoReagentSelectorComponent?> entity)
    {
        return !Resolve(entity, ref entity.Comp)
            ? null
            : entity.Comp.SelectedEntry?.SmokeEntityId;
    }

    public ProtoId<ReagentPrototype>? GetReagent(Entity<MCXenoReagentSelectorComponent?> entity)
    {
        return !Resolve(entity, ref entity.Comp)
            ? null
            : entity.Comp.SelectedEntry?.ReagentId;
    }

    /// <summary>
    /// Tries to inject the selected reagent into the target's solution.
    /// </summary>
    public bool TryInjectReagent(
        Entity<MCXenoReagentSelectorComponent?> entity,
        EntityUid targetUid,
        FixedPoint2 amount,
        string solutionId = "chemicals")
    {
        var reagentId = GetReagent(entity);
        if (reagentId is null)
            return false;

        return _solutionContainer.TryGetSolution(targetUid, solutionId, out var solution) &&
               _injection.TryInject(targetUid, solution.Value, new ReagentId(reagentId.Value.Id, null), amount);
    }
}
