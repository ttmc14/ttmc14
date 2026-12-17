using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._MC.Nuke.Generator.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MCNukeDiskGeneratorComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public EntProtoId SpawnId;

    [DataField, AutoNetworkedField]
    public Color Color = Color.Red;

    [DataField, AutoNetworkedField]
    public TimeSpan InteractionTime = TimeSpan.FromSeconds(15);

    [DataField, AutoNetworkedField]
    public FixedPoint2 OverallProgress;

    [DataField, AutoNetworkedField]
    public FixedPoint2 CheckpointProgress;

    [DataField, AutoNetworkedField]
    public FixedPoint2 StepSize = 0.2;

    [DataField, AutoNetworkedField]
    public TimeSpan StepDuration = TimeSpan.FromSeconds(90);

    [DataField, AutoNetworkedField]
    public SpriteSpecifier.Rsi? MapIconOn;
}
