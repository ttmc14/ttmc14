using Robust.Shared.Prototypes;

namespace Content.Shared.Random;

/// <summary>
/// Associates each possible result with its relative probability.
/// </summary>
public interface IWeightedRandomPrototype<T> : IPrototype
    where T : notnull
{
    [ViewVariables]
    public Dictionary<T, float> Weights { get; }
}
