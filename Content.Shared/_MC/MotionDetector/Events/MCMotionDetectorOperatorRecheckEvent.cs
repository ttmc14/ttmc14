namespace Content.Shared._MC.MotionDetector.Events;

/// <summary>
/// Rechecks the operator once the detector has finished moving between containers.
/// </summary>
internal sealed class MCMotionDetectorOperatorRecheckEvent(EntityUid detector, EntityUid user) : EntityEventArgs
{
    public readonly EntityUid Detector = detector;
    public readonly EntityUid User = user;
}
