using System.Numerics;

namespace Content.Server._MC.AI.Planner.Objects;

internal readonly record struct ActionData(
    BigInteger Preconditions,
    BigInteger Required,
    BigInteger Effects,
    BigInteger Preserved,
    BigInteger Values,
    float Cost);
