using Content.Shared._MC.Particles;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Chemistry.Systems;

/// <summary>
/// Applies an injection and shows a reagent-colored burst when the target receives a dose.
/// </summary>
public sealed class MCReagentInjectionSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly IPrototypeManager _prototypes = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;

    /// <summary>
    /// Adds the dose and returns whether the full amount fit in the solution.
    /// </summary>
    public bool TryInject(EntityUid target, Entity<SolutionComponent> solution, ReagentId reagent, FixedPoint2 amount)
    {
        var addedAll = _solutions.TryAddReagent(solution, reagent, amount, out var accepted);
        if (_net.IsServer && accepted > FixedPoint2.Zero && _prototypes.TryIndex(reagent.Prototype, out var prototype))
        {
            var tint = Color.InterpolateBetween(prototype.SubstanceColor, Color.White, 0.18f);
            _particles.Play("MCParticleReagentInjection", _transform.GetMapCoordinates(target), tint: tint);
        }

        return addedAll;
    }
}
