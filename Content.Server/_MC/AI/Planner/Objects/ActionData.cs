namespace Content.Server._MC.AI.Planner.Objects;

internal readonly record struct ActionData(
    MCAIState Preconditions,
    MCAIState Required,
    MCAIState Effects,
    MCAIState Preserved,
    MCAIState Values,
    float Cost);
