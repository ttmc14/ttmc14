using Robust.Shared.Serialization;

namespace Content.Shared._MC.Roomba;

/// <summary>
/// Identifies the vacuum control panel.
/// </summary>
[Serializable, NetSerializable]
public enum MCRoombaUi
{
    Key,
}

/// <summary>
/// Lists recoverable items and selectable cleaning areas.
/// </summary>
[Serializable, NetSerializable]
public sealed class MCRoombaState(
    Dictionary<NetEntity, string> items,
    Dictionary<string, bool> areas,
    bool online) : BoundUserInterfaceState
{
    public readonly Dictionary<NetEntity, string> Items = items;
    public readonly Dictionary<string, bool> Areas = areas;
    public readonly bool Online = online;
}

/// <summary>
/// Requests one item from this console.
/// </summary>
[Serializable, NetSerializable]
public sealed class MCRoombaRetrieveMessage(NetEntity item) : BoundUserInterfaceMessage
{
    public readonly NetEntity Item = item;
}

/// <summary>
/// Enables or disables a mapped area.
/// </summary>
[Serializable, NetSerializable]
public sealed class MCRoombaAreaMessage(string area, bool enabled) : BoundUserInterfaceMessage
{
    public readonly string Area = area;
    public readonly bool Enabled = enabled;
}
