using Content.Shared.Explosion.Components;

using Content.Shared.Destructible;
using Content.Shared.Explosion.EntitySystems;
using Robust.Shared.Network;

namespace Content.Shared._MC.Explosion;

public sealed class MCExplosiveSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly SharedExplosionSystem _explosions = null!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MCExplosiveComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<MCExplosiveComponent, DestructionEventArgs>(OnDestruction);
    }

    private void OnDestruction(Entity<MCExplosiveComponent> entity, ref DestructionEventArgs args)
    {
        if (_net.IsClient || !entity.Comp.ExplodeOnDestruction)
            return;

        _explosions.TriggerExplosive(entity, delete: false);
    }

    private void OnStartup(Entity<MCExplosiveComponent> ent, ref ComponentStartup args)
    {
        var comp = ent.Comp;
        if (comp.Falloff <= 0)
        {
            Log.Error($"MCExplosiveComponent on entity {ent.Owner} ({MetaData(ent.Owner).EntityPrototype}) has Falloff <= 0. Aborting calculation.");
            return;
        }

        var explosive = EnsureComp<ExplosiveComponent>(ent.Owner);
        explosive.MaxIntensity = comp.Power;
        explosive.IntensitySlope = comp.Falloff * 2f;

        var radius = comp.Power / comp.Falloff;
        explosive.TotalIntensity = radius * radius * comp.Power * 1.2f;

        if (comp.ExplosionType is not null)
            explosive.ExplosionType = comp.ExplosionType.Value;

        explosive.CanCreateVacuum = false;
    }
}
