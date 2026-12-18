namespace Content.Shared._MC.Medical.Revive;

public abstract class MCReviveSharedSystem : EntitySystem
{
    /// <summary>
    /// Checks for the patient's player session and prompts them to return if they left their body.
    /// </summary>
    /// <returns>Whether the patient has a player session.</returns>
    public abstract bool SendReviveRequest(EntityUid targetUid);
}
