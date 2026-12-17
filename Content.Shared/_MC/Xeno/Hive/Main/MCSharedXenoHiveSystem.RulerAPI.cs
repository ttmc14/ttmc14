using Content.Shared._MC.Xeno.Hive.Components;
using Content.Shared._MC.Xeno.Hive.Events;

namespace Content.Shared._MC.Xeno.Hive.Systems.Main;

public abstract partial class MCSharedXenoHiveSystem
{
    public bool AddRuler(Entity<MCXenoHiveComponent?> entity, EntityUid rulerUid)
    {
        if (!_mcHiveQuery.Resolve(entity, ref entity.Comp))
            return false;

        if (entity.Comp.Rulers.Contains(rulerUid))
            return false;

        entity.Comp.Rulers.Add(rulerUid);
        Dirty(entity);

        var ev = new MCXenoHiveRulerAdded(rulerUid, entity.Owner);
        RaiseLocalEvent(entity, ref ev);

        _rmcXenoAnnounce.AnnounceSameHive(rulerUid, Loc.GetString("mc-xeno-hive-ruler-new"));
        return true;
    }

    /// <summary>
    /// Removes a ruler from a live hive and synchronizes the updated roster.
    /// </summary>
    /// <returns>True if the ruler was still registered in the hive.</returns>
    public bool RemoveRuler(Entity<MCXenoHiveComponent?> entity, EntityUid rulerUid)
    {
        // During map shutdown the hive can disappear before its rulers.
        if (TerminatingOrDeleted(entity.Owner) || !_mcHiveQuery.Resolve(entity, ref entity.Comp, false) ||
            !entity.Comp.Rulers.Remove(rulerUid))
            return false;

        Dirty(entity);
        return true;
    }

    public bool HasRuler(Entity<MCXenoHiveComponent?> entity)
    {
        if (!_mcHiveQuery.Resolve(entity, ref entity.Comp, false))
            return false;

        return entity.Comp.Rulers.Count > 0;
    }

    #region Member utilities

    public bool MemberAddRuler(EntityUid uid)
    {
        if (!_rmcHiveMemberQuery.TryComp(uid, out var hiveMemberComponent) || !hiveMemberComponent.Hive.HasValue)
            return false;

        return AddRuler(hiveMemberComponent.Hive.Value, uid);
    }

    public bool MemberRemoveRuler(EntityUid uid)
    {
        if (!_rmcHiveMemberQuery.TryComp(uid, out var hiveMemberComponent) || !hiveMemberComponent.Hive.HasValue)
            return false;

        return RemoveRuler(hiveMemberComponent.Hive.Value, uid);
    }

    public bool MemberHasRuler(EntityUid uid)
    {
        if (!_rmcHiveMemberQuery.TryComp(uid, out var hiveMemberComponent))
            return false;

        return hiveMemberComponent.Hive is not null && HasRuler(hiveMemberComponent.Hive.Value);
    }

    #endregion
}
