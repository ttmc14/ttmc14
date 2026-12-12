using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using Content.Server._MC.AI.Planner;
using Content.Server.Ghost.Roles.Components;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.Examine;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Server.Player;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;

namespace Content.Server._MC.AI;

public sealed partial class MCAISystem
{
    [Dependency] private readonly IPrototypeManager _prototypes = null!;
    [Dependency] private readonly ISerializationManager _serialization = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;
    [Dependency] private readonly SharedMindSystem _mind = null!;
    [Dependency] private readonly IPlayerManager _players = null!;

    private void OnAgentMapInit(Entity<MCAIAgentComponent> entity, ref MapInitEvent args)
    {
        if (HasComp<XenoComponent>(entity))
        {
            RemComp<GhostTakeoverAvailableComponent>(entity);
            RemComp<GhostRoleComponent>(entity);
        }

        // Keep the saved YAML configuration independent of the expanded runtime lists.
        entity.Comp.Goals = [.. entity.Comp.InlineGoals];
        entity.Comp.Sensors = [.. entity.Comp.InlineSensors];
        entity.Comp.Actions = [.. entity.Comp.InlineActions];
        foreach (var preset in entity.Comp.Presets.Values)
        {
            // Timers and action state belong to the agent, including when two castes use the same preset.
            var modules = _serialization.CreateCopy(_prototypes.Index(preset).Modules, notNullableOverride: true);
            entity.Comp.Goals.AddRange(modules.Goals.Values);
            entity.Comp.Sensors.AddRange(modules.Sensors.Values);
            entity.Comp.Actions.AddRange(modules.Actions.Values);
        }

        foreach (var action in entity.Comp.Actions)
        {
            entity.Comp.Memory.StateWriteKeys(action.Preconditions);
            entity.Comp.Memory.StateWriteKeys(action.Effects);
        }

        foreach (var goal in entity.Comp.Goals)
        {
            entity.Comp.Memory.StateWriteKeys(goal.DesiredState);
            entity.Comp.Memory.StateWriteKeys(goal.Preconditions);
        }

        if (!TryOrderSensors(entity.Comp.Sensors))
        {
            Log.Warning($"Cyclic MCAI sensor filters on {ToPrettyString(entity)}.");
        }

        foreach (var sensor in entity.Comp.Sensors)
        {
            entity.Comp.Memory.StateWriteKeys(sensor.Filter);
        }

        EnsureComp<MCAIPlanningComponent>(entity).Domain =
            new MCAIPlanningDomain(entity.Comp.Actions, entity.Comp.Goals);
        AgentWake((entity, entity.Comp));
    }

    internal static bool TryOrderSensors(List<MCAISensorInternal> sensors)
    {
        var available = new HashSet<string>();
        foreach (var sensor in sensors)
        {
            available.Add(sensor.ConditionKey);
        }

        var ordered = new List<MCAISensorInternal>(sensors.Count);
        var pending = new List<MCAISensorInternal>(sensors);
        var published = new HashSet<string>();
        while (pending.Count > 0)
        {
            var previous = ordered.Count;
            for (var i = 0; i < pending.Count; i++)
            {
                var sensor = pending[i];
                var ready = true;
                foreach (var key in sensor.Filter.Keys)
                {
                    if (available.Contains(key) && !published.Contains(key))
                    {
                        ready = false;
                        break;
                    }
                }

                if (!ready)
                    continue;

                pending.RemoveAt(i--);
                ordered.Add(sensor);
                published.Add(sensor.ConditionKey);
            }

            if (ordered.Count == previous)
                return false;
        }

        sensors.Clear();
        sensors.AddRange(ordered);
        return true;
    }

    private void OnAgentShutdown(Entity<MCAIAgentComponent> entity, ref ComponentShutdown args)
    {
        AgentSleep((entity, entity.Comp));
    }

    private void OnAgentStateChanged(Entity<MCAIAgentComponent> entity, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
        {
            AgentSleep((entity, entity.Comp));
            CancelPendingActions(entity);
            return;
        }

        AgentWake((entity, entity.Comp));
    }

    private void OnAgentPlayerAttach(EntityUid uid, MCAIAgentComponent agent, PlayerAttachedEvent args)
    {
        if (HasComp<XenoComponent>(uid))
        {
            EntityUid? previous = null;
            if (_mind.TryGetMind(args.Player, out _, out var mind) && mind.CurrentEntity is { } current &&
                current != uid && _mind.CanControl(current))
            {
                previous = current;
            }

            if (!_players.SetAttachedEntity(args.Player, previous))
            {
                _players.SetAttachedEntity(args.Player, null);
            }

            return;
        }

        AgentSleep((uid, agent));
    }

    private void OnAgentPlayerDetach(EntityUid uid, MCAIAgentComponent agent, PlayerDetachedEvent args)
    {
        AgentWake((uid, agent));
    }

    private void OnMindControlAttempt(Entity<MCAIAgentComponent> entity, ref MindControlAttemptEvent args)
    {
        if (HasComp<XenoComponent>(entity))
        {
            args.Cancelled = true;
        }
    }

    private void OnExamined(EntityUid uid, MCAIAgentComponent agent, ExaminedEvent args)
    {
        if (HasComp<XenoComponent>(uid))
        {
            args.PushText(Loc.GetString("mc-ai-examine"));
        }
    }
}
