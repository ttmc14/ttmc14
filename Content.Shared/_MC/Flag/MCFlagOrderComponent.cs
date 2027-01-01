using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Flag;

[RegisterComponent, NetworkedComponent]
public sealed partial class MCFlagOrderComponent : Component
{
    [DataField]
    public TimeSpan RepeatInterval = TimeSpan.FromSeconds(3);

    [DataField]
    public float HeldRadius = 5f;

    [DataField]
    public int HeldMultiplier = 1;

    [DataField]
    public TimeSpan HeldDuration = TimeSpan.FromSeconds(10);

    [DataField]
    public float DeployedRadius = 7f;

    [DataField]
    public int DeployedMultiplier = 2;

    [DataField]
    public TimeSpan DeployedDuration = TimeSpan.FromSeconds(30);

    [DataField]
    public Angle DeployedRotation = Angle.Zero;

    [DataField]
    public bool GiveFocus = true;

    [DataField]
    public bool GiveMove = true;

    [DataField]
    public bool GiveHold = true;
}
