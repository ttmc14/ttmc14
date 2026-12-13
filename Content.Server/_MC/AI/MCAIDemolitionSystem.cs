using System.Numerics;
using Content.Server._RMC14.Light;
using Content.Server.Destructible;
using Content.Server.Weapons.Melee;
using Content.Shared._MC.Xeno.Plasma.Systems;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Power;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Acid;
using Content.Shared._RMC14.Xenonids.Construction;
using Content.Shared._RMC14.Xenonids.Construction.ResinWhisper;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Actions.Events;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Tag;
using Content.Shared.Wall;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.AI;

public sealed class MCAIDemolitionSystem : EntitySystem
{
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly DestructibleSystem _destructible = null!;
    [Dependency] private readonly SharedRMCPowerSystem _power = null!;
    [Dependency] private readonly SharedXenoAcidSystem _acid = null!;
    [Dependency] private readonly SharedRMCActionsSystem _rmcActions = null!;
    [Dependency] private readonly SharedActionsSystem _actions = null!;
    [Dependency] private readonly MCXenoPlasmaSystem _plasma = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly SharedMapSystem _maps = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly TurfSystem _turf = null!;
    [Dependency] private readonly TagSystem _tags = null!;
    [Dependency] private readonly SharedPhysicsSystem _physics = null!;
    [Dependency] private readonly MeleeWeaponSystem _melee = null!;
    [Dependency] private readonly RMCLightBulbSystem _lights = null!;

    internal const float Reach = 1.45f;
    private static readonly Vector2i[] ApproachOffsets = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];
    private static readonly ProtoId<TagPrototype> Structure = "Structure";
    private static readonly ProtoId<TagPrototype> Airlock = "Airlock";

    internal bool IsProtected(EntityUid target)
    {
        return TerminatingOrDeleted(target) || HasComp<GodmodeComponent>(target) ||
               HasComp<XenoFriendlyComponent>(target) || HasComp<ResinDoorComponent>(target) ||
               HasComp<MCAIReconTargetComponent>(target);
    }

    internal bool TryGetBreakDamage(EntityUid target, out float remaining)
    {
        remaining = 0f;
        if (!_destructible.TryGetDestroyedAt(target, out var threshold) || threshold >= FixedPoint2.MaxValue ||
            !TryComp<DamageableComponent>(target, out var damage) || damage.TotalDamage >= threshold)
            return false;

        remaining = (threshold.Value - damage.TotalDamage).Float();
        return true;
    }

    internal float? EstimateMeleeSeconds(EntityUid user, float remaining, EntityUid weapon,
        MeleeWeaponComponent melee)
    {
        var damage = _melee.GetDamage(weapon, user, melee).GetTotal().Float();
        var rate = _melee.GetAttackRate(weapon, user, melee);
        var dps = damage * rate;
        return dps > 0f ? remaining / dps : null;
    }

    internal bool CanBreakLight(EntityUid target)
    {
        return _lights.CanBreakOnAttack(target);
    }

    internal bool CanClearConstruction(EntityUid agent, EntityUid target)
    {
        return !IsProtected(target) && (TryGetBreakDamage(target, out _) || CanBreakLight(target) ||
            FindAcid(agent, target, out _) is not null);
    }

    internal bool IsConstructionObstruction(EntityUid target)
    {
        var (layer, _) = _physics.GetHardCollision(target);
        return (layer & (int) MCAISystem.ApproachMask) != 0 ||
               HasComp<BlockXenoConstructionComponent>(target) || _tags.HasAnyTag(target, Structure, Airlock);
    }

    internal bool TryFindApproach(EntityUid agent, EntityUid target, Predicate<EntityCoordinates> deferred,
        out EntityCoordinates approach)
    {
        approach = EntityCoordinates.Invalid;
        if (Transform(target).GridUid is not { } gridUid || Transform(target).MapID != Transform(agent).MapID ||
            !TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        var start = _transform.WithEntityId(Transform(agent).Coordinates, gridUid);
        var destination = _transform.WithEntityId(Transform(target).Coordinates, gridUid);
        if (InReach(agent, target))
        {
            approach = start;
            return true;
        }

        var targetTile = _maps.TileIndicesFor(gridUid, grid, destination);
        var from = _transform.ToMapCoordinates(destination);
        var wallMounted = HasComp<WallMountComponent>(target);
        var best = float.MaxValue;
        foreach (var offset in ApproachOffsets)
        {
            var index = targetTile + offset;
            if (!_maps.TryGetTileRef(gridUid, grid, index, out var tile) || tile.Tile.IsEmpty ||
                _turf.IsTileBlocked(gridUid, index, MCAISystem.ApproachMask, grid))
                continue;

            var site = _maps.GridTileToLocal(gridUid, grid, index);
            var score = Vector2.DistanceSquared(start.Position, site.Position);
            if (score >= best || deferred(site))
                continue;

            var position = _transform.ToMapCoordinates(site);
            var reachable = wallMounted
                ? _interaction.InRangeUnobstructed(position, target, Reach, MCAISystem.ApproachMask)
                : _interaction.InRangeUnobstructed(position, from, Reach,
                    MCAISystem.ApproachMask, entity => entity == target);
            if (!reachable)
                continue;

            best = score;
            approach = site;
        }

        return best < float.MaxValue;
    }

    internal bool InReach(EntityUid agent, EntityUid target)
    {
        if (HasComp<WallMountComponent>(target))
            return _interaction.InRangeUnobstructed(agent, target, Reach, MCAISystem.ApproachMask, overlapCheck: false);

        return _interaction.InRangeUnobstructed(agent, new EntityCoordinates(target, Vector2.Zero), Reach,
            MCAISystem.ApproachMask, uid => uid == target);
    }

    internal bool TrySabotageReactor(EntityUid agent, EntityUid target)
    {
        if (!TryComp<RMCFusionReactorComponent>(target, out var reactor) ||
            !_power.CanSabotageReactor((target, reactor)))
            return false;

        _interaction.InteractHand(agent, target);
        return _doAfter.GetRunningDoAfter(agent) is not null;
    }

    internal bool TryUseAcid(EntityUid agent, EntityUid target, float? meleeSeconds = null)
    {
        if (FindAcid(agent, target, out var duration) is not { } ability ||
            meleeSeconds is { } remaining && duration.TotalSeconds > remaining ||
            !TryComp<EntityTargetActionComponent>(ability, out var entityAction) ||
            !_actions.ValidateEntityTarget(agent, target, (ability, entityAction)))
            return false;

        var attempt = new ActionAttemptEvent(agent);
        RaiseLocalEvent(ability, ref attempt);
        var rmcAttempt = new RMCActionUseAttemptEvent(agent, target);
        RaiseLocalEvent(ability, ref rmcAttempt);
        if (attempt.Cancelled || rmcAttempt.Cancelled || !_actions.SetEventTarget(ability, target) ||
            _actions.GetEvent(ability) is not XenoCorrosiveAcidEvent action)
            return false;

        _actions.PerformAction(agent, ability, action, predicted: false);
        return _doAfter.GetRunningDoAfter(agent) is not null || _acid.IsMelted(target);
    }

    private Entity<ActionComponent>? FindAcid(EntityUid agent, EntityUid target, out TimeSpan duration)
    {
        duration = TimeSpan.MaxValue;
        if (IsProtected(target) || !HasComp<CorrodibleComponent>(target) || _acid.IsMelted(target))
            return null;

        Entity<ActionComponent>? best = null;
        foreach (var ability in _rmcActions.GetActionsWithEvent<XenoCorrosiveAcidEvent>(agent))
        {
            if (!_actions.ValidAction(ability) || _actions.GetEvent(ability) is not XenoCorrosiveAcidEvent action ||
                !_plasma.HasPlasma(agent, action.PlasmaCost.Float() + 40f) ||
                !_acid.TryGetCorrosionTime(agent, target, action, out var time) || time >= duration)
                continue;

            best = ability;
            duration = time;
        }

        return best;
    }
}
