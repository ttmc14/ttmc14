using System.Numerics;

namespace Content.Server._MC.AI.Planner.Objects;

internal readonly record struct Node(BigInteger State, int Parent, int Action, float Cost);
