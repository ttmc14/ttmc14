namespace Content.Shared.StationRecords;

/// <summary>
/// Station record keys. These should be stored somewhere,
/// preferably within an ID card.
/// This refers to both the id and station. This is suitable for an access reader field etc,
/// but when you already know the station just store the id itself.
/// </summary>
[DataDefinition]
public partial struct StationRecordKey : IEquatable<StationRecordKey>
{
    [DataField]
    public uint Id { get; private set; }

    [DataField("station")]
    public EntityUid OriginStation { get; private set; }

    public static StationRecordKey Invalid = default;

    public StationRecordKey(uint id, EntityUid originStation)
    {
        Id = id;
        OriginStation = originStation;
    }

    public bool Equals(StationRecordKey other)
    {
        return Id == other.Id && OriginStation.Id == other.OriginStation.Id;
    }

    public override bool Equals(object? obj)
    {
        return obj is StationRecordKey other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Id, OriginStation);
    }

    public bool IsValid() => OriginStation.IsValid();
}
