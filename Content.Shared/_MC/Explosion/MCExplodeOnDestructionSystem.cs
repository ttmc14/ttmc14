using Content.Shared._MC.Explosion.Components;
using Content.Shared.Destructible;
using Content.Shared.Explosion.EntitySystems;
using Robust.Shared.Analyzers;
using Robust.Shared.Network;

namespace Content.Shared._MC.Explosion;

/// <summary>
/// Routes confirmed destruction to the standard explosion system.
/// </summary>
public sealed partial class MCExplodeOnDestructionSystem : EntitySystem
{
    [Dependency] private INetManager _net = null!;
    [Dependency] private SharedExplosionSystem _explosions = null!;

    [SubscribeLocalEvent]
    private void OnDestruction(Entity<MCExplodeOnDestructionComponent> entity, ref DestructionEventArgs args)
    {
        if (_net.IsClient)
            return;

        _explosions.TriggerExplosive(entity, delete: false);
    }
}
