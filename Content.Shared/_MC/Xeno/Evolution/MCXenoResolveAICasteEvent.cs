using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Evolution;

/// <summary>
/// Allows the current AI controller to confirm the autonomous variant of a validated evolution choice.
/// </summary>
[ByRefEvent]
public record struct MCXenoResolveAICasteEvent(EntProtoId Caste, EntProtoId? Variant = null);
