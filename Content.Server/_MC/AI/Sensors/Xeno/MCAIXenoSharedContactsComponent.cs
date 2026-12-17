using Robust.Shared.Map;

namespace Content.Server._MC.AI.Sensors.Xeno;

/// <summary>
/// Keeps recent sightings contributed by nearby hive members.
/// </summary>
[RegisterComponent]
[Access(typeof(MCAIXenoPerceptionSystem))]
public sealed partial class MCAIXenoSharedContactsComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    internal readonly Dictionary<(MapId Map, Vector2i Sector), MCAIXenoSighting> Sightings = [];

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextPrune;
}

internal readonly record struct MCAIXenoSighting(EntityUid Target, EntityUid Observer, TimeSpan Expires);
