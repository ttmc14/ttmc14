using Content.Shared._MC.Utilities;
using Content.Shared._MC.Xeno.Evolution.Components;
using Content.Shared._MC.Xeno.Hive.Components;
using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Hive;
using JetBrains.Annotations;

namespace Content.Shared._MC.Xeno.Hive.Systems.Main;

public abstract partial class MCSharedXenoHiveSystem
{
    /// <summary>
    /// Number of larva points generated per regular human.
    /// Used in calculating how many Xenos can spawn per active human.
    /// </summary>
    [PublicAPI]
    public const float LarvaPointsRegular = 3.25f;

    /// <summary>
    /// Number of points required to spawn one Xeno job.
    /// </summary>
    [PublicAPI]
    public const float XenoJobPointsNeeded = 10f;

    /// <summary>
    /// Number of marine job points required for one xenomorph in Crash.
    /// </summary>
    public const float CrashXenoJobPointsNeeded = 9f;

    /// <summary>
    /// Base smoothing value for silo larva generation.
    /// Prevents fully linear scaling from silo count.
    /// </summary>
    [PublicAPI]
    public const float SiloOutputPonderation = 2f;

    /// <summary>
    /// Base larva point generation per active marine.
    /// </summary>
    [PublicAPI]
    public const float SiloBaseOutputPerMarine = 1f;

    /// <summary>
    /// Additional larva generation multiplier when hijack is active.
    /// </summary>
    [PublicAPI]
    public const float HijackMultiplier = 3f;

    /// <summary>
    /// Calculates larva generation for the hive based on:
    /// resin silos, active marines, xeno population and round modifiers.
    /// </summary>
    /// <param name="siloCount">Amount of active resin silos.</param>
    /// <param name="activeXenos">Current amount of living xenos.</param>
    /// <param name="isHijacked">Whether hijack state is active.</param>
    /// <param name="siloScaling">Current round larva scaling modifier.</param>
    /// <returns>Larva points generated this tick.</returns>
    public float CalculateLarvaSpawnRate(
        int siloCount,
        bool isHijacked,
        float siloScaling)
    {
        if (DefaultHive is null)
            return 0f;

        var activeXenos = GetLivingXenos(DefaultHive.Value);
        var activeHumans = GetLiving<MarineComponent>();

        var spawnRate = CalculateBaseLarvaOutput(siloCount, activeHumans);

        // Hijack bonus
        spawnRate *= isHijacked ? HijackMultiplier : 1f;

        // Round scaling factor
        spawnRate *= siloScaling;

        // Scale based on current marine-to-xeno ratio
        spawnRate *= CalculatePopulationBalanceModifier(activeHumans, activeXenos);

        return spawnRate;
    }

    /// <summary>
    /// Calculates base larva output from silo count and active marine count.
    /// Applies normalization so a single silo remains stable regardless
    /// of ponderation changes.
    /// </summary>
    private static float CalculateBaseLarvaOutput(int siloCount, int activeHumans)
    {
        var spawnRate = siloCount > 0
            ? SiloOutputPonderation + siloCount
            : 0;

        spawnRate *= SiloBaseOutputPerMarine * activeHumans;
        spawnRate /= 1f + SiloOutputPonderation;

        return spawnRate;
    }

    /// <summary>
    /// Calculates a balance modifier based on the current marine-to-xeno ratio
    /// compared to the optimal ratio.
    /// Clamped to prevent excessive scaling.
    /// </summary>
    private static float CalculatePopulationBalanceModifier(int activeHumans, int activeXenos)
    {
        const float optimalRatio = XenoJobPointsNeeded / LarvaPointsRegular;

        if (activeXenos <= 0)
            return 1f;

        var currentRatio = activeHumans / (float) activeXenos;
        return float.Clamp(float.Round(currentRatio / optimalRatio, 2), 0.5f, 2f);
    }

    public Dictionary<int, int> GetAvailableTierSlots(Entity<MCXenoHiveComponent> hive, int minTier = 2, int maxTier = 3)
    {
        var totalSlots = GetTierSlots(hive, minTier, maxTier);
        var livingXenoPerTier = new Dictionary<int, int>();

        var query = EntityQueryEnumerator<XenoComponent, HiveMemberComponent>();
        while (query.MoveNext(out var uid, out var xeno, out var hiveMember))
        {
            if (hiveMember.Hive != hive.Owner || _mobState.IsDead(uid))
                continue;

            livingXenoPerTier.TryAdd(xeno.Tier, 0);
            livingXenoPerTier[xeno.Tier]++;
        }

        foreach (var (tier, value) in totalSlots)
        {
            var occupied = livingXenoPerTier.GetValueOrDefault(tier, 0);
            totalSlots[tier] = int.Max(value - occupied, 0);
        }

        return totalSlots;
    }

    /// <summary>
    /// Calculates the total number of Xeno slots per tier in a hive.
    /// Takes into account the number of active humans and applies all hive-specific modifiers.
    /// </summary>
    /// <param name="hive">The hive entity to calculate slots for.</param>
    /// <param name="activeHumans">Number of humans currently active in the game.</param>
    /// <param name="minTier">Minimum tier to include in calculations.</param>
    /// <param name="maxTier">Maximum tier to include in calculations.</param>
    /// <returns>A dictionary mapping tier numbers to total slots.</returns>
    public Dictionary<int, int> GetTierSlots(Entity<MCXenoHiveComponent> hive, int activeHumans, int minTier, int maxTier)
    {
        var tiers = GetTiers(hive);
        var tierSlots = minTier < 2 || maxTier > 3
            ? CalculateOtherTierSlots(tiers, activeHumans, minTier, maxTier)
            : new Dictionary<int, int>(2);

        var calculateTierTwo = minTier <= 2 && maxTier >= 2;
        var calculateTierThree = minTier <= 3 && maxTier >= 3;
        var tierTwoCount = tiers.GetValueOrDefault(2);
        var tierThreeCount = tiers.GetValueOrDefault(3);

        var jobPoints = hive.Comp.Configuration.Evolution.XenoJobPointsNeeded;
        var pointsPerXeno = jobPoints > 0 ? jobPoints : XenoJobPointsNeeded;
        var ratedXenos = activeHumans * (LarvaPointsRegular / pointsPerXeno);
        var otherXenos = GetBurrowedLarva((hive, hive)) + tiers.GetValueOrDefault(0) + tiers.GetValueOrDefault(1)
            + tiers.GetValueOrDefault(4);

        if (calculateTierTwo)
        {
            var adjustedXenos = float.Max(ratedXenos - tierTwoCount - tierThreeCount, otherXenos);
            tierSlots[2] = (int) float.Floor(adjustedXenos) + 1 - tierThreeCount;
        }

        if (calculateTierThree)
        {
            var adjustedXenos = float.Max(ratedXenos - tierThreeCount, otherXenos + tierTwoCount);
            tierSlots[3] = (int) float.Floor(adjustedXenos / 3f) + 1;
        }

        ApplySlotModifiers(hive, tierSlots);

        if (calculateTierTwo)
        {
            tierSlots[2] = int.Max(tierSlots[2], tierTwoCount);
        }

        if (calculateTierThree)
        {
            tierSlots[3] = int.Max(tierSlots[3], int.Max(tierThreeCount, 1));
        }

        return tierSlots;
    }

    public Dictionary<int, int> GetTierSlots(Entity<MCXenoHiveComponent> hive, int minTier = 2, int maxTier = 3)
    {
        return GetTierSlots(hive, GetLiving<MarineComponent>(), minTier, maxTier);  // TODO: shitcode detected
    }

    /// <summary>
    /// Calculates the cumulative sum of slots for all tiers below the current tier.
    /// Used as a lower bound when assigning slots per tier.
    /// </summary>
    private static Dictionary<int, int> CalculateCumulativeLower(Dictionary<int, int> tiers, int minTier, int maxTier)
    {
        var cumulative = new Dictionary<int, int>();
        var sum = 0;

        for (var tier = 0; tier <= maxTier; tier++)
        {
            if (tier >= minTier)
                cumulative[tier] = sum;

            sum += tiers.GetValueOrDefault(tier);
        }

        return cumulative;
    }

    /// <summary>
    /// Calculates the cumulative sum of slots for all tiers above the current tier.
    /// Used as an upper bound when assigning slots per tier.
    /// </summary>
    private static Dictionary<int, int> CalculateCumulativeUpper(Dictionary<int, int> tiers, int minTier, int maxTier)
    {
        var cumulative = new Dictionary<int, int>();
        var sum = 0;

        for (var tier = maxTier; tier >= minTier; tier--)
        {
            sum += tiers.GetValueOrDefault(tier);
            cumulative[tier] = sum;
        }

        return cumulative;
    }

    /// <summary>
    /// Calculates slots for tiers outside the tier-two and tier-three caste limits.
    /// </summary>
    private static Dictionary<int, int> CalculateOtherTierSlots(
        Dictionary<int, int> tiers,
        int activeHumans,
        int minTier,
        int maxTier)
    {
        var ratedXeno = (int) float.Floor(activeHumans * (LarvaPointsRegular / XenoJobPointsNeeded));
        var cumulativeLower = CalculateCumulativeLower(tiers, minTier, maxTier);
        var cumulativeUpper = CalculateCumulativeUpper(tiers, minTier, maxTier);
        var result = new Dictionary<int, int>();

        for (var tier = minTier; tier <= maxTier; tier++)
        {
            if (tier is 2 or 3)
                continue;

            var adjustedXeno = int.Max(ratedXeno - cumulativeUpper[tier], cumulativeLower[tier]);
            result[tier] = int.Max(adjustedXeno + 1, 1);
        }

        return result;
    }

    /// <summary>
    /// Applies additional slot modifications from hive configuration and hive members.
    /// </summary>
    private void ApplySlotModifiers(Entity<MCXenoHiveComponent> hive, Dictionary<int, int> slots)
    {
        // Add additional slots from general configuration
        slots.MergeSumInPlace(hive.Comp.Configuration.General.AdditionalSlots);

        // Iterate through all entities with evolution slot effects and belonging to this hive
        var query = EntityQueryEnumerator<MCXenoEvolutionAffectSlotsComponent, HiveMemberComponent>();
        while (query.MoveNext(out _, out var component, out var hiveMemberComponent))
        {
            if (hiveMemberComponent.Hive is not {} hiveUid)
                continue;

            if (hive.Owner != hiveUid)
                continue;

            slots.MergeSumInPlace(component.Slots); // Merge member-specific slots
        }
    }

    private int GetLiving<T>(Predicate<Entity<T>>? predicate = null) where T : IComponent
    {
        var total = 0;
        var query = EntityQueryEnumerator<T>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (_mobStateQuery.TryComp(uid, out var mobState) && _mobState.IsDead(uid, mobState))
                continue;

            if (predicate != null && !predicate((uid, comp)))
                continue;

            total++;
        }

        return total;
    }
}
