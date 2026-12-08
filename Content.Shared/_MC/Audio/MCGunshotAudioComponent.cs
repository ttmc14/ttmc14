using Robust.Shared.GameStates;

namespace Content.Shared._MC.Audio;

/// <summary>
/// Marks a gunshot audio stream and stores its original volume on each listener.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCGunshotAudioSystem))]
public sealed partial class MCGunshotAudioComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public float BaseVolume;
}
