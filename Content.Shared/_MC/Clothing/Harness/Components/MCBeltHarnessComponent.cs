using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Clothing.Harness.Components;

/// <summary>
/// Keeps one clipped item tethered to the wearer and defines where it is caught when dropped.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCBeltHarnessSystem))]
public sealed partial class MCBeltHarnessComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Item;

    [DataField]
    public string[] CatchSlots = [ "suitstorage", "back" ];

    [DataField]
    public SoundSpecifier? ClipSound;
}

[Serializable, NetSerializable]
public enum MCBeltHarnessVisuals : byte
{
    Clipped,
}
