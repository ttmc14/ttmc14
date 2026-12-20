using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Engineering.PlasmaCutter;

/// <summary>
/// Signals that a plasma cutting attempt has ended.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class MCPlasmaCutDoAfterEvent : SimpleDoAfterEvent;
