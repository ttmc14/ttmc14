using Robust.Shared.GameStates;

namespace Content.Shared._MC.Clothing.Harness.Components;

/// <summary>
/// Identifies the belt tethered to this item.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCBeltHarnessSystem))]
public sealed partial class MCBeltHarnessItemComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Harness;
}
