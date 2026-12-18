using Content.Shared._MC.Xeno.Plasma.Components;
using Content.Shared._RMC14.Xenonids.Plasma;
using Content.Shared._RMC14.Xenonids.Weeds;
using Content.Shared.FixedPoint;

namespace Content.Shared._MC.Xeno.Plasma.Systems;

public sealed class MCXenoPlasmaSystem : EntitySystem
{
    [Dependency] private readonly XenoPlasmaSystem _xenoPlasma = null!;

    private EntityQuery<XenoPlasmaComponent> _query;
    private EntityQuery<MCXenoPlasmaComponent> _mcQuery;

    public override void Initialize()
    {
        base.Initialize();

        _query = GetEntityQuery<XenoPlasmaComponent>();
        _mcQuery = GetEntityQuery<MCXenoPlasmaComponent>();
    }

    public bool TryTransferPlasma(EntityUid sourceUid, EntityUid targetUid, float amount)
    {
        if (!CanTransferPlasma(sourceUid, targetUid, amount))
            return false;

        var transferred = MathF.Min(amount, GetMaxPlasma(targetUid) - GetPlasma(targetUid));
        RemovePlasma(sourceUid, transferred);
        RegenPlasma(targetUid, transferred);
        return true;
    }

    public bool CanTransferPlasma(EntityUid sourceUid, EntityUid targetUid, float amount)
    {
        if (sourceUid == targetUid || amount <= 0)
            return false;

        if (!_query.TryComp(targetUid, out _) || !_mcQuery.TryComp(targetUid, out var mcTargetComponent))
            return false;

        if (!mcTargetComponent.CanBeGivenPlasma)
            return false;

        return !IsFullPlasma(targetUid) && HasPlasma(sourceUid, amount);
    }

    public bool HasPlasma(EntityUid uid, float amount)
    {
        return _query.TryComp(uid, out var component)
               && _xenoPlasma.HasPlasma((uid, component), amount);
    }

    #region Regen

    /// <summary>
    /// Checks whether another xenomorph can replenish this reserve.
    /// </summary>
    public bool CanReceivePlasma(EntityUid uid)
    {
        return _query.HasComp(uid) && (!_mcQuery.TryComp(uid, out var target) || target.CanBeGivenPlasma);
    }

    /// <summary>
    /// Adds a bonus to passive recovery on friendly weeds, respecting the normal regeneration cap.
    /// </summary>
    public void RegenWeedBonus(EntityUid uid, float multiplier)
    {
        if (!_query.TryComp(uid, out var plasma) ||
            !TryComp<AffectableByWeedsComponent>(uid, out var weeds) || !weeds.OnFriendlyWeeds)
        {
            return;
        }

        var current = plasma.Plasma;
        var weedRegen = plasma.PlasmaRegenOnWeeds;
        var room = GetWeedRegenLimit(uid) - current.Float();
        if (room > 0)
            RegenPlasma(uid, MathF.Min(room, weedRegen.Float() * multiplier));
    }

    /// <summary>
    /// Sets the maximum plasma that passive regeneration can reach. A limit of -1 removes the cap.
    /// </summary>
    /// <returns>The previous cap, or null if the entity does not have a plasma reserve.</returns>
    public int? SetPassiveRegenLimit(EntityUid uid, int limit)
    {
        if (!_query.TryComp(uid, out var component))
            return null;

        var previous = component.PlasmaRegenLimit;
        if (previous != limit)
        {
            component.PlasmaRegenLimit = limit;
            Dirty(uid, component);
        }

        return previous;
    }

    public void RegenPlasma(EntityUid uid, float amount)
    {
        if (!_query.TryComp(uid, out var component))
            return;

        _xenoPlasma.RegenPlasma((uid, component), amount);
    }

    public void RegenPlasma(Entity<XenoPlasmaComponent?> entity, float amount)
    {
        if (!_query.Resolve(entity, ref entity.Comp, false))
            return;

        _xenoPlasma.RegenPlasma(entity, amount);
    }

    public void RegenPlasmaMax(EntityUid uid)
    {
        if (!_query.TryComp(uid, out var component))
            return;

        _xenoPlasma.RegenPlasma((uid, component), component.MaxPlasma);
    }

    #endregion

    #region Remove

    /// <summary>
    /// Removes plasma through a hostile drain unless the target is immune.
    /// </summary>
    public void DrainPlasma(EntityUid uid, float amount)
    {
        if (_mcQuery.TryComp(uid, out var component) && component.ImmuneToPlasmaDrain)
            return;

        RemovePlasma(uid, amount);
    }

    public void RemovePlasma(EntityUid uid, float amount)
    {
        if (!_query.TryComp(uid, out var component))
            return;

        _xenoPlasma.RemovePlasma((uid, component), amount);
    }

    public void RemovePlasma(Entity<XenoPlasmaComponent?> entity, float amount)
    {
        if (!_query.Resolve(entity, ref entity.Comp, false))
            return;

        _xenoPlasma.RemovePlasma((entity, entity.Comp), amount);
    }

    public bool TryRemovePlasma(EntityUid uid, float amount)
    {
        if (!_query.TryComp(uid, out var component))
            return false;

        var previous = component.Plasma;
        if (previous == FixedPoint2.Zero)
            return false;

        RemovePlasma((uid, component), amount);
        return previous >= amount;
    }

    #endregion

    #region Get

    public float GetPlasma(EntityUid uid)
    {
        if (!_query.TryComp(uid, out var component))
            return 0;

        var plasma = component.Plasma;
        return plasma.Float();
    }

    public float GetMaxPlasma(EntityUid uid)
    {
        return !_query.TryComp(uid, out var component)
            ? 0
            : component.MaxPlasma;
    }

    /// <summary>
    /// Checks the plasma regeneration cap for this caste on weeds.
    /// </summary>
    /// <returns>The reachable plasma level, or zero if this caste cannot regenerate on weeds.</returns>
    public float GetWeedRegenLimit(EntityUid uid)
    {
        if (!_query.TryComp(uid, out var plasma) || plasma.PlasmaRegenOnWeeds <= 0)
            return 0;

        return plasma.PlasmaRegenLimit < 0
            ? plasma.MaxPlasma
            : Math.Min(plasma.MaxPlasma, plasma.PlasmaRegenLimit);
    }

    public float GetPlasmaNormalized(EntityUid uid)
    {
        if (!_query.TryComp(uid, out var component))
            return 0;

        if (component.MaxPlasma == 0)
            return 0;

        var plasma = component.Plasma;
        return float.Clamp(plasma.Float() / component.MaxPlasma, 0, 1);
    }

    #endregion

    public bool IsFullPlasma(EntityUid uid)
    {
        return _query.TryComp(uid, out var component) && component.Plasma >= component.MaxPlasma;
    }
}
