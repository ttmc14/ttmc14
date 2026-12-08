using Content.Shared._MC.AI.Modules;
using Content.Shared._MC.Xeno.Abilities.General.TransferPlasma;
using Content.Shared._MC.Xeno.Heal;
using Content.Shared._MC.Xeno.Hive.Systems.Main;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.Mobs.Systems;

namespace Content.Server._MC.AI.Sensors.Xeno;

public sealed partial class MCAISensorXenoAlly : MCAISensorNearestComponent<MCAISensorXenoAlly>
{
    public override TimeSpan UpdateInterval => TimeSpan.FromSeconds(0.5);

    [DataField]
    public bool NeedsPlasma;
}

public sealed class MCAISensorXenoAllySystem : MCAISensorNearestWithComponentSystem<MCAISensorXenoAlly, XenoComponent>
{
    [Dependency] private readonly MCSharedXenoHiveSystem _hive = null!;
    [Dependency] private readonly MCXenoHealSystem _heal = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly SharedRMCFlammableSystem _flammable = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;

    protected override float GetPriority(EntityUid candidate, MCAISensorXenoAlly sensor)
    {
        if (sensor.NeedsPlasma)
            return 1f - _plasma.GetPlasmaNormalized(candidate);

        var maxHealth = _heal.GetHealthAlive(candidate);
        return maxHealth > 0 ? 1f - _heal.GetHealth(candidate) / maxHealth : 0f;
    }

    protected override bool IsCandidate(EntityUid agent, EntityUid candidate, MCAISensorXenoAlly sensor)
    {
        if (!_hive.FromSameHive(agent, candidate) || _mobState.IsDead(candidate))
            return false;

        var needsAid = sensor.NeedsPlasma
            ? TryComp<MCXenoTransferPlasmaComponent>(agent, out var transfer) &&
              _plasma.GetPlasmaNormalized(candidate) < 0.4f &&
              _plasma.CanTransferPlasma(agent, candidate, transfer.Amount)
            : !_flammable.IsOnFire(candidate) && _heal.CheckHealthThreshold(candidate, 0.8f);
        return needsAid;
    }
}
