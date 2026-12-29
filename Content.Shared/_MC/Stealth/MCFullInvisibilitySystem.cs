using System.Diagnostics.CodeAnalysis;
using Content.Shared._RMC14.Stealth;
using Robust.Shared.Analyzers;
using Robust.Shared.Network;

namespace Content.Shared._MC.Stealth;

/// <summary>
/// Applies complete invisibility without overwriting an existing cloak.
/// </summary>
public sealed partial class MCFullInvisibilitySystem : EntitySystem
{
    [Dependency] private INetManager _net = null!;

    /// <summary>
    /// Starts full invisibility and returns the component that owns the effect when successful.
    /// </summary>
    public bool TryStart(EntityUid uid, [NotNullWhen(true)] out MCFullInvisibilityComponent? cloak)
    {
        cloak = null;
        if (_net.IsClient || TerminatingOrDeleted(uid) || HasComp<MCFullInvisibilityComponent>(uid) ||
            HasComp<EntityActiveInvisibleComponent>(uid))
            return false;

        cloak = AddComp<MCFullInvisibilityComponent>(uid);
        if (!HasComp<EntityTurnInvisibleComponent>(uid))
            cloak.Visuals = AddComp<EntityTurnInvisibleComponent>(uid);

        var active = AddComp<EntityActiveInvisibleComponent>(uid);
        active.Opacity = 0f;
        Dirty(uid, active);
        cloak.Active = active;
        return true;
    }

    /// <summary>
    /// Ends the supplied effect if it still owns the entity's invisibility.
    /// </summary>
    public void Stop(EntityUid uid, MCFullInvisibilityComponent? cloak)
    {
        if (cloak is not null && TryComp<MCFullInvisibilityComponent>(uid, out var current) && current == cloak)
            RemComp(uid, current);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<MCFullInvisibilityComponent> cloak, ref ComponentShutdown args)
    {
        if (_net.IsClient || TerminatingOrDeleted(cloak))
            return;

        if (TryComp<EntityActiveInvisibleComponent>(cloak, out var active) && active == cloak.Comp.Active)
            RemComp(cloak, active);

        if (!HasComp<EntityActiveInvisibleComponent>(cloak) &&
            TryComp<EntityTurnInvisibleComponent>(cloak, out var visuals) && visuals == cloak.Comp.Visuals)
            RemComp(cloak, visuals);
    }
}
