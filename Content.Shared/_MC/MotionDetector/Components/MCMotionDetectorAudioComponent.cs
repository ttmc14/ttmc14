using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.MotionDetector.Components;

/// <summary>
/// Configures sensor sounds and marks detection alerts for per-listener volume control.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCMotionDetectorAudioSystem))]
public sealed partial class MCMotionDetectorAudioComponent : Component
{
    /// <summary>
    /// Configured on a detector to play when a scan finds a hostile contact.
    /// </summary>
    [DataField]
    public SoundSpecifier? DetectionSound;

    [DataField]
    public SoundSpecifier? ActivateSound;

    [DataField]
    public SoundSpecifier? DeactivateSound;

    [DataField]
    public bool AlertOnDecoys = true;

    /// <summary>
    /// The volume of a playing alert before the listening client's gain is applied.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float? BaseVolume;
}
