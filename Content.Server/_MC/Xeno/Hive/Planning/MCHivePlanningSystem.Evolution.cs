using System.Linq;
using Content.Server._MC.AI.Actions;
using Content.Shared.DoAfter;
using Content.Shared._MC.Xeno.Evolution;
using Content.Shared._MC.Xeno.Hive.Planning;
using Content.Shared._RMC14.Xenonids.Evolution;
using Content.Shared._RMC14.Xenonids;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.Xeno.Hive.Planning;

public sealed partial class MCHivePlanningSystem
{
    [Dependency] private readonly MCXenoEvolutionSystem _casteRules = null!;

    private EntProtoId[] GetEvolutionChoices(EntityUid uid, MCHiveMemberComponent member)
    {
        if (member.Evolutions.Count == 0 || member.CheckEvolutionAfter > _timing.CurTime ||
            HasComp<MCAIEvolutionComponent>(uid) || !TryComp<XenoEvolutionComponent>(uid, out var evo) ||
            evo.Points < evo.Max || _health.GetHealth(uid) < _health.GetHealthAlive(uid) - 1f)
            return [];

        member.CheckEvolutionAfter = _timing.CurTime + TimeSpan.FromSeconds(3);
        var available = _casteRules.GetAvailable(uid);
        return member.Evolutions.Keys.Where(available.Contains).ToArray();
    }

    private Dictionary<EntityUid, Dictionary<EntProtoId, int>> GetRoster()
    {
        var rosters = new Dictionary<EntityUid, Dictionary<EntProtoId, int>>();
        var query = EntityQueryEnumerator<XenoComponent>();
        while (query.MoveNext(out var other, out var xeno))
        {
            if (!_mobs.IsAlive(other) || _hives.GetHive(other) is not { } hive)
                continue;

            EntProtoId role = xeno.Role.Id;
            if (TryComp<MCAIEvolutionComponent>(other, out var evolution) && HasComp<ActiveDoAfterComponent>(other))
            {
                role = evolution.Caste;
            }

            if (!rosters.TryGetValue(hive.Owner, out var counts))
            {
                rosters[hive.Owner] = counts = [];
            }

            counts[role] = counts.GetValueOrDefault(role) + 1;
        }

        return rosters;
    }

    internal static EntProtoId? ChooseEvolution(Unit unit, Dictionary<EntProtoId, int> counts,
        MCHivePlanPrototype strategy)
    {
        var builders = counts.GetValueOrDefault(strategy.PrimaryBuilder) +
            counts.GetValueOrDefault(strategy.AdvancedBuilder);
        var isBuilder = unit.Role == strategy.PrimaryBuilder || unit.Role == strategy.AdvancedBuilder;
        EntProtoId? choice = null;
        var best = float.MaxValue;
        foreach (var caste in unit.Choices)
        {
            var builds = caste == strategy.PrimaryBuilder || caste == strategy.AdvancedBuilder;
            if (isBuilder && builders <= 1 && !builds)
                continue;

            // Keep a builder first, then fill missing combat roles before duplicating a caste.
            var score = builds ? builders : counts.GetValueOrDefault(caste);
            var priority = builds && builders == 0 ? -1f : score / (caste == strategy.PreferredGuard ? 1.5f : 1f);
            if (priority >= best)
                continue;

            best = priority;
            choice = caste;
        }

        if (choice is { } selected)
        {
            counts[unit.Role] = counts.GetValueOrDefault(unit.Role) - 1;
            counts[selected] = counts.GetValueOrDefault(selected) + 1;
        }

        return choice;
    }
}
