using Content.Shared._MC.Xeno.Hive.Events;
using Content.Shared._MC.Xeno.Hive.Join;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Robust.Shared.Network;

namespace Content.Shared._MC.Xeno.Constructions.Silo;

public sealed class MCXenoSiloSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoSiloComponent, MapInitEvent>(OnAvailable);
        SubscribeLocalEvent<MCXenoSiloComponent, MCXenoHiveChangedEvent>(OnHiveChanged);
    }

    private void OnAvailable(Entity<MCXenoSiloComponent> silo, ref MapInitEvent args)
    {
        NotifyHive(silo);
    }

    private void OnHiveChanged(Entity<MCXenoSiloComponent> silo, ref MCXenoHiveChangedEvent args)
    {
        NotifyHive(silo);
    }

    private void NotifyHive(EntityUid silo)
    {
        if (_net.IsClient || _hive.GetHive(silo) is not { } hive)
            return;

        var available = new MCBurrowedLarvaSpawnPointAvailableEvent(hive);
        RaiseLocalEvent(ref available);
    }
}
