using System.Collections.Generic;
using System.Numerics;
using Content.Server._MC.Xeno.Hive.Planning;
using Content.Shared._MC.Xeno.Hive.Planning;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Tests._MC.AI;

[TestFixture]
public sealed class MCHivePlanningTest
{
    private static readonly EntityUid Grid = new(1);
    private static readonly EntityUid Hive = new(2);
    private static readonly EntityUid Builder = new(3);
    private static readonly EntProtoId Drone = "MCXenoDrone";
    private static readonly EntProtoId Hivelord = "MCXenoHivelord";
    private static readonly EntProtoId Defender = "MCXenoDefender";

    [Test]
    public void SiteKeepsItsBuilderEvenWhenACloserJobAppears()
    {
        var near = new Vector2i(1, 0);
        var far = new Vector2i(2, 0);
        var survey = Survey(near, far);
        survey.Reservations[Site(near)] = new EntityUid(4);
        var layout = new MCHivePlanningSystem.BaseLayout(survey, [],
        [
            new MCHivePlanningSystem.Site(near, Site(near), MCHiveOrder.Plant, true, null, null),
            new MCHivePlanningSystem.Site(far, Site(far), MCHiveOrder.Plant, true, null, null),
        ], []);
        var builder = Unit(Site(far));

        Assert.That(MCHivePlanningSystem.ChooseWork(builder, layout, []).Destination, Is.EqualTo(Site(far).Position));
        survey.Reservations.Clear();
        Assert.That(MCHivePlanningSystem.ChooseWork(builder, layout, []).Destination, Is.EqualTo(Site(far).Position));
        Assert.That(MCHivePlanningSystem.ChooseWork(builder with { PreviousSite = EntityCoordinates.Invalid },
            layout, []).Destination, Is.EqualTo(Site(near).Position));
    }

    [Test]
    public void BasePlanKeepsItsExistingJellyDepot()
    {
        var depot = new Vector2i(1, 0);
        var survey = Survey(depot, new Vector2i(2, 0)) with { PreviousDepot = depot };
        var layout = MCHivePlanningSystem.PlanBase(survey, buildsWells: false, makesJelly: true);

        Assert.That(layout.Blueprint[Site(depot)], Is.EqualTo(MCHiveOrder.StockJelly));
        Assert.That(layout.Blueprint[Site(Vector2i.Zero)], Is.EqualTo(MCHiveOrder.Plant));
    }

    [Test]
    public void EvolutionKeepsTheLastBuilderInAConstructionCaste()
    {
        var builder = Unit(EntityCoordinates.Invalid) with { Choices = [Defender, Hivelord] };
        var roster = new Dictionary<EntProtoId, int> { [Drone] = 1 };

        var chosen = MCHivePlanningSystem.ChooseEvolution(builder, roster, new MCHivePlanPrototype());
        Assert.That(chosen, Is.EqualTo(Hivelord));
        Assert.That(roster[Hivelord], Is.EqualTo(1));
        Assert.That(roster[Drone], Is.Zero);
    }

    private static MCHivePlanningSystem.BaseSurvey Survey(Vector2i first, Vector2i second)
    {
        var tiles = new Dictionary<Vector2i, MCHivePlanningSystem.BaseTile>();
        foreach (var index in new[] { Vector2i.Zero, first, second })
        {
            tiles[index] = new MCHivePlanningSystem.BaseTile(Site(index), true, true, true, false,
                false, false, MCHiveOrder.None, null);
        }

        return new MCHivePlanningSystem.BaseSurvey(Hive, Grid, Vector2i.Zero, null, new MCHivePlanPrototype(),
            [Vector2i.Zero], [], tiles, []);
    }

    private static MCHivePlanningSystem.Unit Unit(EntityCoordinates previous)
    {
        return new MCHivePlanningSystem.Unit(Builder, Hive, Grid, Vector2.Zero, true, true, false,
            null, Drone, [], previous, false, false, Vector2i.Zero, false, null);
    }

    private static EntityCoordinates Site(Vector2i tile) => new(Grid, tile.X + 0.5f, tile.Y + 0.5f);
}
