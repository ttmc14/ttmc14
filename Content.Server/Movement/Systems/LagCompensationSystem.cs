using Content.Server._RMC14.Movement;
using Content.Server.Movement.Components;
using Robust.Server.Player;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server.Movement.Systems;

/// <summary>
/// Stores a buffer of previous positions of the relevant entity.
/// Can be used to check the entity's position at a recent point in time.
/// </summary>
public sealed class LagCompensationSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;

    // I figured 500 ping is max, so 1.5 is 750.
    // Max ping I've had is 350ms from aus to spain.
    public TimeSpan BufferTime = TimeSpan.FromMilliseconds(750);

    // RMC14
    [Dependency] private readonly RMCLagCompensationSystem _rmcLagCompensation = default!;

    public override void Initialize()
    {
        base.Initialize();
        Log.Level = LogLevel.Info;
        SubscribeLocalEvent<LagCompensationComponent, MoveEvent>(OnLagMove);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var curTime = _timing.CurTime;
        var earliestTime = curTime - BufferTime;

        // Cull any old ones from active updates
        // Probably fine to include ignored.
        var query = AllEntityQuery<LagCompensationComponent>();

        while (query.MoveNext(out var comp))
        {
            while (comp.Positions.TryPeek(out var pos))
            {
                if (pos.Time < earliestTime)
                {
                    comp.PreviousPose = (pos.Position, pos.Rotation);
                    comp.Positions.Dequeue();
                    continue;
                }

                break;
            }
        }
    }

    private void OnLagMove(EntityUid uid, LagCompensationComponent component, ref MoveEvent args)
    {
        if (!args.NewPosition.EntityId.IsValid())
            return; // probably being sent to nullspace for deletion.

        if (component.Positions.Count == 0)
            component.PreviousPose = (args.OldPosition, args.OldRotation);

        component.Positions.Enqueue((_timing.CurTime, args.NewPosition, args.NewRotation));
    }

    public (EntityCoordinates Coordinates, Angle Angle) GetCoordinatesAngle(EntityUid uid, ICommonSession? pSession,
        TransformComponent? xform = null)
    {
        if (!Resolve(uid, ref xform))
            return (EntityCoordinates.Invalid, Angle.Zero);

        if (pSession == null || !TryComp<LagCompensationComponent>(uid, out var lag) || lag.Positions.Count == 0)
            return (xform.Coordinates, xform.LocalRotation);

        var angle = Angle.Zero;
        var coordinates = EntityCoordinates.Invalid;
        var ping = pSession.Channel.Ping;
        // Use 1.5 due to the trip buffer.
        var offset = _timing.CurTick - _rmcLagCompensation.GetLastRealTick(pSession.UserId).Value;
        var offsetTime = offset.Value * _timing.TickPeriod;
        if (offsetTime > BufferTime)
            offsetTime = TimeSpan.Zero;

        var sentTime = _timing.CurTime - offsetTime;

        TimeSpan? found = null;
        foreach (var pos in lag.Positions)
        {
            if (found != null && found != pos.Time)
                break;

            coordinates = pos.Position;
            angle = pos.Rotation;

            if (pos.Time >= sentTime)
                found ??= pos.Time;
        }

        if (coordinates == default)
        {
            Log.Debug($"No long comp coords found, using {xform.Coordinates}");
            coordinates = xform.Coordinates;
            angle = xform.LocalRotation;
        }
        else
        {
            Log.Debug($"Actual coords is {xform.Coordinates} and got {coordinates}");
        }

        return (coordinates, angle);
    }

    /// <summary>
    /// Looks up the last pose at or before the given time in the movement buffer.
    /// </summary>
    /// <returns>True when a later buffered move makes a rewind necessary.</returns>
    public bool TryGetPreviousPose(Entity<LagCompensationComponent> entity, TimeSpan time,
        out EntityCoordinates coordinates, out Angle rotation)
    {
        (coordinates, rotation) = entity.Comp.PreviousPose;
        foreach (var move in entity.Comp.Positions)
        {
            if (move.Time > time)
                return true;

            (coordinates, rotation) = (move.Position, move.Rotation);
        }

        return false;
    }

    public Angle GetAngle(EntityUid uid, ICommonSession? session, TransformComponent? xform = null)
    {
        var (_, angle) = GetCoordinatesAngle(uid, session, xform);
        return angle;
    }

    public EntityCoordinates GetCoordinates(EntityUid uid, ICommonSession? session, TransformComponent? xform = null)
    {
        var (coordinates, _) = GetCoordinatesAngle(uid, session, xform);
        return coordinates;
    }
}
