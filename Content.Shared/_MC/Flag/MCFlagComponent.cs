using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Flag;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MCFlagComponent : Component
{
    [DataField, AutoNetworkedField]
    public FlagMode Mode = FlagMode.Item;

    [DataField, AutoNetworkedField]
    public int? Id;

    [DataField, AutoNetworkedField]
    public string? DeployFixture = "deploy";
}

[Serializable, NetSerializable]
public enum FlagMode
{
    Item,
    Off,
    On
}

[Serializable, NetSerializable]
public enum FlagLayers
{
    Layer
}

[Serializable, NetSerializable]
public enum MCFlagVisuals
{
    Layer,
    Planted
}
