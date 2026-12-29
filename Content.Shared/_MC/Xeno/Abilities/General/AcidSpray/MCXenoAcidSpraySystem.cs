using System.Collections.Generic;
using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Emote;
using Content.Shared._RMC14.Movement;
using Content.Shared._RMC14.Xenonids.Construction.Nest;
using Content.Shared._RMC14.Xenonids.Parasite;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Maps;
using Content.Shared.Standing;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Stunnable;
using Content.Shared.Tag;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.General.AcidSpray;

public sealed partial class MCXenoAcidSpraySystem
    : MCXenoAbilitySystem<MCXenoAcidSprayComponent, MCXenoAcidSprayActionEvent>
{
    [Dependency] private readonly DamageableSystem _damage = null!;
    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly IRobustRandom _random = null!;
    [Dependency] private MCXenoAbilityTargetSystem _targets = null!;
    [Dependency] private readonly SharedRMCEmoteSystem _emotes = null!;
    [Dependency] private readonly SharedAudioSystem _audio = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedMapSystem _map = null!;
    [Dependency] private readonly SharedRMCFlammableSystem _flammable = null!;
    [Dependency] private readonly SharedStunSystem _stun = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly StandingStateSystem _standing = null!;
    [Dependency] private readonly TagSystem _tag = null!;
    [Dependency] private readonly TurfSystem _turf = null!;
    [Dependency] private readonly TemporarySpeedModifiersSystem _speed = null!;
    [Dependency] private readonly EntityLookupSystem _lookup = null!;

    private readonly HashSet<EntityUid> _blockingCandidates = new();
    private readonly HashSet<EntityUid> _occupants = new();
    private TimeSpan _nextPoolTick = TimeSpan.MaxValue;

    protected override bool AutoUse => false;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoAcidSprayComponent, MCXenoAcidSprayDoAfterEvent>(OnWindupComplete);
        SubscribeLocalEvent<MCXenoAcidSprayPoolComponent, StepTriggerAttemptEvent>(OnStepAttempt);
        SubscribeLocalEvent<MCXenoAcidSprayPoolComponent, StepTriggeredOnEvent>(OnStep);
        SubscribeLocalEvent<MCXenoAcidSprayPoolComponent, MapInitEvent>(OnPoolMapInit);
        SubscribeLocalEvent<MCXenoAcidSprayPoolComponent, EntityUnpausedEvent>(OnPoolUnpaused);
        SubscribeLocalEvent<MCXenoAcidSprayWaveComponent, ComponentShutdown>(OnWaveShutdown);
    }

    protected override void OnUse(Entity<MCXenoAcidSprayComponent> entity, ref MCXenoAcidSprayActionEvent args)
    {
        var target = GetNetCoordinates(args.Target);
        if (!TryGetRoute(entity, GetCoordinates(target), out _, out _, out _))
            return;

        if (entity.Comp.Windup <= TimeSpan.Zero)
        {
            args.Handled = Release(entity, args.Action, target);
            return;
        }

        var ev = new MCXenoAcidSprayDoAfterEvent(GetNetEntity(args.Action), target);
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, entity, entity.Comp.Windup, ev, entity)
        {
            BreakOnMove = true,
        });
    }

    private void OnWindupComplete(Entity<MCXenoAcidSprayComponent> entity, ref MCXenoAcidSprayDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || !TryGetEntity(args.Action, out var action))
            return;

        args.Handled = true;
        if (Release(entity, action.Value, args.Target))
            StartUseDelay(entity, action.Value);
    }

    private bool Release(Entity<MCXenoAcidSprayComponent> entity, EntityUid action, NetCoordinates target)
    {
        if (!TryGetRoute(entity, GetCoordinates(target), out var grid, out var start, out var end) ||
            !TryUse(entity, action))
        {
            return false;
        }

        _audio.PlayPredicted(entity.Comp.Sound, entity, entity);
        if (_net.IsClient)
            return true;

        var wave = EnsureComp<MCXenoAcidSprayWaveComponent>(entity);
        wave.Grid = grid;
        wave.Previous = start;
        wave.Remaining.Clear();
        var route = new SprayRoute(start, end, entity.Comp.MaxTiles);
        while (route.MoveNext(out var tile))
            wave.Remaining.Enqueue(tile);
        wave.NextStep = _timing.CurTime;
        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (_net.IsClient)
            return;

        var now = _timing.CurTime;
        var waves = EntityQueryEnumerator<MCXenoAcidSprayWaveComponent, MCXenoAcidSprayComponent>();
        while (waves.MoveNext(out var uid, out var wave, out var spray))
        {
            if (now < wave.NextStep)
                continue;

            if (!AdvanceWave((uid, spray), wave) || wave.Remaining.Count == 0)
                RemComp<MCXenoAcidSprayWaveComponent>(uid);
        }

        if (now < _nextPoolTick)
            return;

        _nextPoolTick = TimeSpan.MaxValue;
        var pools = EntityQueryEnumerator<MCXenoAcidSprayPoolComponent>();
        while (pools.MoveNext(out var uid, out var pool))
        {
            if (EntityManager.IsQueuedForDeletion(uid))
                continue;

            if (now >= pool.NextTick)
            {
                pool.NextTick = now + pool.ResidualInterval;
                var xform = Transform(uid);
                if (xform.GridUid is { } gridUid &&
                    TryComp<MapGridComponent>(gridUid, out var grid) &&
                    _map.TryGetTileRef(gridUid, grid, xform.Coordinates, out var tile))
                {
                    AffectOccupants((uid, pool), grid, tile, impact: false);
                }
            }

            SchedulePoolTick(pool.NextTick);
        }
    }

    private void OnPoolMapInit(Entity<MCXenoAcidSprayPoolComponent> pool, ref MapInitEvent args)
    {
        if (_net.IsClient)
            return;

        SchedulePoolTick(pool.Comp.NextTick);
    }

    private void OnPoolUnpaused(Entity<MCXenoAcidSprayPoolComponent> pool, ref EntityUnpausedEvent args)
    {
        if (_net.IsClient)
            return;

        pool.Comp.FreshUntil += args.PausedTime;
        pool.Comp.NextTick += args.PausedTime;
        _nextPoolTick = _timing.CurTime;
    }

    private void OnWaveShutdown(Entity<MCXenoAcidSprayWaveComponent> wave, ref ComponentShutdown args)
    {
        if (_net.IsClient)
            return;

        if (wave.Comp.DamageSource is { } source)
            QueueDel(source);
    }

    private void SchedulePoolTick(TimeSpan due)
    {
        if (due < _nextPoolTick)
            _nextPoolTick = due;
    }

    private bool AdvanceWave(Entity<MCXenoAcidSprayComponent> entity, MCXenoAcidSprayWaveComponent wave)
    {
        if (!wave.Remaining.TryDequeue(out var next) || !TryComp<MapGridComponent>(wave.Grid, out var grid))
            return false;

        var canSpread = TryGetSprayTile(entity.Comp, wave.Grid, grid, wave.Previous, next,
            wave.Remaining.TryPeek(out var following) ? following : null,
            out var tile, out var blocker, out var stopsWave, out var hitsTileObjects);
        if (hitsTileObjects)
            DamageRazorwire(entity, wave, grid, tile, blocker);

        if (blocker is { } barricade)
            DamageStructure(entity, wave, barricade, entity.Comp.StructureDamage);

        if (!canSpread)
            return false;

        SpawnPool(entity, wave, grid, tile);
        wave.Previous = next;
        wave.NextStep += entity.Comp.StepDelay;
        return !stopsWave;
    }

    private void DamageStructure(
        Entity<MCXenoAcidSprayComponent> entity,
        MCXenoAcidSprayWaveComponent wave,
        EntityUid target,
        DamageSpecifier damage)
    {
        wave.DamageSource ??= Spawn(entity.Comp.StructureDamageSource, MapCoordinates.Nullspace);
        if (_damage.TryChangeDamage(target, damage, origin: entity, tool: wave.DamageSource) is not { } applied ||
            applied.GetTotal() <= 0 || TerminatingOrDeleted(target))
        {
            return;
        }

        FlashHit(target, entity.Comp.StructureHitFlashColor);
        _audio.PlayPvs(entity.Comp.StructureHitSound, target);
    }

    private void DamageRazorwire(
        Entity<MCXenoAcidSprayComponent> entity,
        MCXenoAcidSprayWaveComponent wave,
        MapGridComponent grid,
        TileRef tile,
        EntityUid? blocker = null)
    {
        List<EntityUid>? targets = null;
        var anchored = _map.GetAnchoredEntitiesEnumerator(tile.GridUid, grid, tile.GridIndices);
        while (anchored.MoveNext(out var uid))
        {
            if (uid == blocker)
                break;

            if (!EntityManager.IsQueuedForDeletion(uid.Value) && _tag.HasTag(uid.Value, entity.Comp.RazorwireTag))
                (targets ??= new List<EntityUid>()).Add(uid.Value);
        }

        if (targets is null)
            return;

        // Damage may destroy a wire and modify the tile's anchored entities.
        var damage = entity.Comp.StructureDamage * entity.Comp.RazorwireDamageMultiplier;
        foreach (var target in targets)
        {
            if (!TerminatingOrDeleted(target) && !EntityManager.IsQueuedForDeletion(target))
                DamageStructure(entity, wave, target, damage);
        }
    }

    private void SpawnPool(
        Entity<MCXenoAcidSprayComponent> entity,
        MCXenoAcidSprayWaveComponent wave,
        MapGridComponent grid,
        TileRef tile)
    {
        var anchored = _map.GetAnchoredEntitiesEnumerator(tile.GridUid, grid, tile.GridIndices);
        while (anchored.MoveNext(out var uid))
        {
            if (!EntityManager.IsQueuedForDeletion(uid.Value) && _tag.HasTag(uid.Value, entity.Comp.ExistingPoolTag))
                return;
        }

        var uidPool = Spawn(entity.Comp.Pool, _map.ToCenterCoordinates(tile));
        var pool = Comp<MCXenoAcidSprayPoolComponent>(uidPool);
        pool.Shooter = entity.Owner;
        pool.FreshUntil = _timing.CurTime + pool.FreshDuration;
        pool.NextTick = _timing.CurTime + pool.ResidualInterval;
        SchedulePoolTick(pool.NextTick);
        if (pool.MaxLifetimeJitterSeconds > 0 && pool.LifetimeJitterStepsPerSecond > 0 &&
            TryComp<TimedDespawnComponent>(uidPool, out var despawn))
        {
            var maxJitterSteps = pool.MaxLifetimeJitterSeconds * pool.LifetimeJitterStepsPerSecond;
            despawn.Lifetime += (float) _random.Next(0, maxJitterSteps + 1) / pool.LifetimeJitterStepsPerSecond;
        }

        DamageRazorwire(entity, wave, grid, tile);
        AffectOccupants((uidPool, pool), grid, tile, impact: true);
    }

    private void AffectOccupants(
        Entity<MCXenoAcidSprayPoolComponent> pool,
        MapGridComponent grid,
        TileRef tile,
        bool impact)
    {
        _occupants.Clear();
        _lookup.GetEntitiesInTile(tile, _occupants, LookupFlags.Dynamic);
        foreach (var target in _occupants)
        {
            var extinguish = impact && _targets.IsXeno(target);
            if (!extinguish && !CanAffectTarget(pool.Comp, target))
                continue;

            var xform = Transform(target);
            if (xform.GridUid != tile.GridUid ||
                _map.TileIndicesFor(tile.GridUid, grid, xform.Coordinates) != tile.GridIndices)
            {
                continue;
            }

            if (extinguish)
                _flammable.Extinguish(target);
            else
                AffectTarget(pool, target, impact);
        }
    }

    private void OnStepAttempt(Entity<MCXenoAcidSprayPoolComponent> pool, ref StepTriggerAttemptEvent args)
    {
        args.Continue = CanAffectTarget(pool.Comp, args.Tripper);
    }

    private void OnStep(Entity<MCXenoAcidSprayPoolComponent> pool, ref StepTriggeredOnEvent args)
    {
        if (_net.IsClient || EntityManager.IsQueuedForDeletion(pool))
            return;

        var impact = _timing.CurTime < pool.Comp.FreshUntil &&
            pool.Comp.Shooter is { } shooter && !TerminatingOrDeleted(shooter);
        AffectTarget(pool, args.Tripper, impact, steppedOn: true);
    }

    private void AffectTarget(
        Entity<MCXenoAcidSprayPoolComponent> pool,
        EntityUid target,
        bool impact,
        bool steppedOn = false)
    {
        if (!CanAffectTarget(pool.Comp, target) ||
            (TryComp<PhysicsComponent>(target, out var physics) && physics.BodyStatus == BodyStatus.InAir))
        {
            return;
        }

        var isMarine = _targets.IsMarine(target);
        if (impact && isMarine)
        {
            _flammable.Extinguish(target);
            if (HasComp<XenoNestedComponent>(target) && HasComp<VictimInfectedComponent>(target))
                return;
        }

        var exposure = EnsureComp<MCXenoAcidSprayExposureComponent>(target);
        var now = _timing.CurTime;
        if (now < exposure.NextHit)
            return;

        exposure.NextHit = now + (impact ? pool.Comp.ImpactHitInterval : pool.Comp.ResidualInterval);
        var damage = impact ? pool.Comp.ImpactDamage : pool.Comp.ResidualDamage;
        if (_damage.TryChangeDamage(target, damage, origin: pool.Comp.Shooter, tool: pool) is { } applied &&
            applied.GetTotal() > 0 && !TerminatingOrDeleted(target))
        {
            FlashHit(target, pool.Comp.HitFlashColor);
            if (isMarine && (impact || steppedOn) && pool.Comp.HitEmote is { } emote)
                _emotes.TryEmoteWithChat(target, emote);
        }

        if (!isMarine)
            return;

        if (impact)
            _stun.TryParalyze(target, pool.Comp.ImpactParalyzeDuration, refresh: true);
        else if (!_standing.IsDown(target) &&
            _speed.CalculateSpeedModifier(target, pool.Comp.ResidualSlowdown) is { } multiplier)
        {
            // Collection expressions for List<T> can emit CollectionsMarshal.SetCount, which the sandbox blocks.
            _speed.ModifySpeed(target, new List<TemporarySpeedModifierSet>(capacity: 1)
            {
                new(pool.Comp.ResidualSlowdownDuration, multiplier, multiplier),
            });
        }
    }

    private bool CanAffectTarget(MCXenoAcidSprayPoolComponent pool, EntityUid target) =>
        _targets.IsMarine(target) && !_targets.IsDead(target) ||
        (_targets.IsVehicle(target) && (pool.Shooter is not { } shooter || _targets.CanTarget(shooter, target)));

    private void FlashHit(EntityUid target, Color color) =>
        ColorFlash.RaiseEffect(color, new List<EntityUid> { target }, Filter.Pvs(target, entityManager: EntityManager));
}
