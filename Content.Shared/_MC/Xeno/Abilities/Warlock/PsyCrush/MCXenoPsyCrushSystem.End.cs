using Robust.Shared.Map.Components;
using Robust.Shared.Spawners;

namespace Content.Shared._MC.Xeno.Abilities.Warlock.PsyCrush;

public sealed partial class MCXenoPsyCrushSystem
{
    [Dependency] private readonly SharedAppearanceSystem _appearance = null!;

    private void OnShutdown(Entity<MCXenoPsyCrushActiveComponent> entity, ref ComponentShutdown _)
    {
        if (TerminatingOrDeleted(entity.Comp.GridUid) || !TryComp<MCXenoPsyCrushComponent>(entity, out var config))
            return;

        ActionSetState<MCXenoPsyCrushActionEvent>(entity, "crush");
        ActionStartUseDelay<MCXenoPsyCrushActionEvent>(entity);

        if (!TerminatingOrDeleted(entity.Comp.OrbUid))
        {
            _appearance.SetData(entity.Comp.OrbUid, MCXenoPsyCrushOrbVisuals.State, MCXenoPsyCrushOrbState.CrushHard);
            EnsureComp<TimedDespawnComponent>(entity.Comp.OrbUid).Lifetime = 0.4f;
        }

        _affected.Clear();

        foreach (var effectUid in entity.Comp.SpawnedEffects)
        {
            if (TerminatingOrDeleted(effectUid))
                continue;

            EnsureComp<TimedDespawnComponent>(effectUid).Lifetime = 0.1f;
        }

        if (_net.IsClient || entity.Comp.AffectedTiles.Count == 0)
            return;

        ApplyFinalDamage(entity, config);
    }

    private void ApplyFinalDamage(Entity<MCXenoPsyCrushActiveComponent> entity, MCXenoPsyCrushComponent config)
    {
        if (!TryComp<MapGridComponent>(entity.Comp.GridUid, out var grid))
            return;

        foreach (var targetUid in GetPotentialVictims(entity, config))
        {
            if (!Targets.CanAreaAttackTarget(entity, targetUid))
                continue;

            // Ignore entities in storages etc.
            if (!IsOnMap(targetUid))
                continue;

            // Ignore god-mod entities
            if (!IsDamageable(targetUid))
                continue;

            var tile = _map.LocalToTile(entity.Comp.GridUid, grid, Transform(targetUid).Coordinates);
            if (!entity.Comp.AffectedTiles.Contains(tile))
                continue;

            if (!_affected.Add(targetUid))
                continue;

            _mcDamageable.DealBombDamage(targetUid, 0, config.Damage, origin: entity);
            if (!Targets.IsVehicle(targetUid))
                _mcStamina.ApplyDamage(targetUid, config.StaminaDamage);

            RaiseEffect(entity.Comp.OrbUid, targetUid);
        }
    }
}
