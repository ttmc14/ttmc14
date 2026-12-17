namespace Content.Server._MC.AI.Planner.Objects;

internal readonly record struct Node(MCAIState State, int Parent, int Action, float Cost);
