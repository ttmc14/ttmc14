using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared.Humanoid;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.Network;

namespace Content.Shared._MC.Xeno.Abilities.Spitter.Globadier;

public sealed class MCXenoGlobadierMineSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoGlobadierMineComponent, StepTriggeredOnEvent>(OnStep);
    }

    private void OnStep(Entity<MCXenoGlobadierMineComponent> mine, ref StepTriggeredOnEvent args)
    {
        if (_net.IsClient || EntityManager.IsQueuedForDeletion(mine))
            return;

        if (!HasComp<HumanoidAppearanceComponent>(args.Tripper) || _hive.FromSameHive(mine.Owner, args.Tripper))
            return;

        var payload = Spawn(mine.Comp.Payload, Transform(mine).Coordinates);
        _hive.SetSameHive(mine.Owner, payload);
        QueueDel(mine);
    }
}
