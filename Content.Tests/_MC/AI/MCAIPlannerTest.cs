using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Content.Server._MC.AI.Actions;
using Content.Server._MC.AI.Planner;
using Content.Shared._MC.AI;
using Content.Shared._MC.AI.Modules;
using NUnit.Framework;

namespace Content.Tests._MC.AI;

[TestFixture]
public sealed class MCAIPlannerTest
{
    [Test]
    public void CompiledRulesReuseActionIndicesAndRespectAvailabilityBetweenRequests()
    {
        var memory = new MCAIMemory();
        var retreat = new MCGoal { Priority = 100, DesiredState = { ["safe"] = true } };
        var build = new MCGoal { Priority = 40, DesiredState = { ["built"] = true } };
        var domain = new MCAIPlanningDomain(
            [
                new MCAIActionMeleeAttack { Effects = { ["built"] = true } },
                new MCAIActionMeleeAttack { Preconditions = { ["ready"] = true }, Effects = { ["safe"] = true } },
                new MCAIActionMeleeAttack { Effects = { ["ready"] = true } },
            ],
            [build, retreat]);
        var planner = new MCAIPlanner();

        var lower = planner.Solve(domain, domain.ReadState(memory), [0, 1],
            [MCAIActionAvailability.Available, MCAIActionAvailability.Unavailable, MCAIActionAvailability.Available]);
        Assert.That(lower.Goal, Is.EqualTo(0));
        Assert.That(lower.Actions, Is.EqualTo(new[] { 0 }));

        var higher = planner.Solve(domain, domain.ReadState(memory), [0, 1],
            [MCAIActionAvailability.Available, MCAIActionAvailability.Available, MCAIActionAvailability.Available]);
        Assert.That(higher.Goal, Is.EqualTo(1));
        Assert.That(higher.Actions, Is.EqualTo(new[] { 2, 1 }));
    }

    [Test]
    public async Task ConcurrentSearchesKeepIndependentFactsAndChooseTheLowestCost()
    {
        var jobs = Enumerable.Range(0, 64).Select(i => Task.Run(() =>
        {
            var memory = new MCAIMemory();
            for (var bit = 0; bit <= 64; bit++)
            {
                memory.StateSet($"fact{bit}", bit == 0);
            }

            var goal = new Dictionary<string, bool> { [$"done{i}"] = true };
            var expensive = new MCAIActionMeleeAttack { Cost = 0.9f, Effects = goal };
            var prepare = new MCAIActionMeleeAttack { Cost = 0.2f, Effects = { ["fact64"] = true } };
            var finish = new MCAIActionMeleeAttack { Cost = 0.1f, Preconditions = { ["fact64"] = true }, Effects = goal };
            var actions = Enumerable.Range(0, 65).Select<int, MCAIActionInternal>(bit =>
                new MCAIActionMeleeAttack { Effects = { [$"unused{bit}"] = true } }).ToList();
            actions.AddRange([expensive, finish, prepare]);
            var result = new List<MCAIActionInternal>();
            Assert.That(MCAIPlanner.Plan(memory, goal, actions, result), Is.True);
            Assert.That(result, Is.EqualTo(new MCAIActionInternal[] { prepare, finish }));
        }));

        await Task.WhenAll(jobs);
    }
}
