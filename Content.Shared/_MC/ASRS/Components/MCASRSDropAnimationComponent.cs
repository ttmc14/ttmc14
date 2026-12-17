using Content.Shared._MC.ASRS.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._MC.ASRS.Components;

/// <summary>
/// Synchronizes the airborne crate sprite with its scheduled touchdown.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(MCASRSDropSystem))]
public sealed partial class MCASRSDropAnimationComponent : Component
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(1.5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField]
    public TimeSpan LandingTime;
}
