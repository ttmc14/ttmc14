using Robust.Shared.GameStates;

namespace Content.Shared._MC.Power.Battery.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(MCBatteryRechargeSystem))]
public sealed partial class MCBatteryRechargeComponent : Component
{
    [DataField]
    public float Amount = 25f;

    [DataField]
    public TimeSpan TimeInterval = TimeSpan.FromSeconds(2f);

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public TimeSpan TimeNext;
}
