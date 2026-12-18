using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Events;
using Content.Shared._MC.AI.Modules;

namespace Content.Server._MC.AI.Sensors;

/// <summary>
/// Reports when an agent has left its assigned floor or entered an excluded area.
/// </summary>
public sealed partial class MCAISensorOutsideTerritory : MCAISensor<MCAISensorOutsideTerritory>
{
    /// <inheritdoc/>
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.1);
}

/// <summary>
/// Publishes the current territory status to the planner.
/// </summary>
public sealed partial class MCAISensorOutsideTerritorySystem : MCAISensorSystem<MCAISensorOutsideTerritory>
{
    [Dependency] private MCAIFloorNavigationSystem _navigation = default!;

    protected override bool? OnSensorUpdate(Entity<MCAIAgentComponent> entity,
        ref MCAISensorUpdate<MCAISensorOutsideTerritory> args)
    {
        return !_navigation.IsInside(entity);
    }
}
