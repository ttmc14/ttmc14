using Robust.Shared.GameStates;

namespace Content.Shared._MC.Flag;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MCHeldFlagComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Range = 2.5f;

    [DataField, AutoNetworkedField]
    public int Strength = 2;

    [DataField, AutoNetworkedField]
    public TimeSpan Duration = TimeSpan.FromSeconds(1.5);

    [DataField, AutoNetworkedField]
    public bool ApplyFocus = true;

    [DataField, AutoNetworkedField]
    public bool ApplyHold = true;

    [DataField, AutoNetworkedField]
    public bool ApplyMove;
}