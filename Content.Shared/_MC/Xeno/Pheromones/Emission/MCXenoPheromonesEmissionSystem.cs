using Content.Shared._MC.Xeno.Abilities.Defiler.ReagentSelector.Events;
using Content.Shared._MC.Xeno.Pheromones.Relay;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Xenonids.Pheromones;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Pheromones.Emission;

public sealed class MCXenoPheromonesEmissionSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly MCXenoPheromonesRelaySystem _relays = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoPheromonesEmissionComponent, MCXenoReagentSelectorSetEvent>(OnSelect);
        SubscribeLocalEvent<MCXenoPheromonesEmissionComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<MCXenoPheromonesEmissionComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnSelect(Entity<MCXenoPheromonesEmissionComponent> xeno, ref MCXenoReagentSelectorSetEvent args)
    {
        if (_net.IsClient)
            return;

        if (!Enum.TryParse<XenoPheromones>(args.Key, out var pheromones))
        {
            StopEmission(xeno);
            return;
        }

        if (!TryComp<MobStateComponent>(xeno, out var mob) || mob.CurrentState != MobState.Alive)
            return;

        const float activationCost = 35f;
        if (!_plasma.HasPlasma(xeno, activationCost))
        {
            _popup.PopupEntity(Loc.GetString("mc-xeno-pheromones-no-plasma"), xeno, xeno);
            return;
        }

        var relay = _relays.SpawnRelayPheromones(xeno, pheromones, xeno.Comp.Range, xeno.Comp.Multiplier);
        if (relay is null)
            return;

        StopEmission(xeno);
        xeno.Comp.Relay = relay;
        xeno.Comp.NextPayment = _timing.CurTime + TimeSpan.FromSeconds(1);
        _plasma.RemovePlasma(xeno.Owner, activationCost);
    }

    private void OnMobStateChanged(Entity<MCXenoPheromonesEmissionComponent> xeno, ref MobStateChangedEvent args)
    {
        if (_net.IsServer && args.NewMobState != MobState.Alive)
            StopEmission(xeno);
    }

    private void OnShutdown(Entity<MCXenoPheromonesEmissionComponent> xeno, ref ComponentShutdown args)
    {
        if (_net.IsServer)
            StopEmission(xeno);
    }

    private void StopEmission(Entity<MCXenoPheromonesEmissionComponent> xeno)
    {
        if (xeno.Comp.Relay is not { } relay)
            return;

        xeno.Comp.Relay = null;
        QueueDel(relay);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        const float upkeep = 2.5f;
        var time = _timing.CurTime;
        var query = EntityQueryEnumerator<MCXenoPheromonesEmissionComponent>();
        while (query.MoveNext(out var uid, out var emitter))
        {
            if (emitter.Relay is not { } relay || time < emitter.NextPayment)
                continue;

            if (TerminatingOrDeleted(relay) || !_plasma.HasPlasma(uid, upkeep))
            {
                StopEmission((uid, emitter));
                continue;
            }

            _plasma.RemovePlasma(uid, upkeep);
            emitter.NextPayment = time + TimeSpan.FromSeconds(1);
        }
    }
}
