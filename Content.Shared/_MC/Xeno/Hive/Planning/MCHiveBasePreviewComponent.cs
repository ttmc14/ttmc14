using System.Linq;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Hive.Planning;

/// <summary>
/// Sends the hive construction layout to the controlling debug observer.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCHiveBasePreviewSystem))]
public sealed partial class MCHiveBasePreviewComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public Dictionary<NetCoordinates, EntProtoId> Sites = [];
}

public sealed class MCHiveBasePreviewSystem : EntitySystem
{
    /// <summary>
    /// Publishes a changed construction plan to this observer.
    /// </summary>
    public void SetSites(EntityUid observer, Dictionary<NetCoordinates, EntProtoId> sites)
    {
        var preview = EnsureComp<MCHiveBasePreviewComponent>(observer);
        if (preview.Sites.Count == sites.Count &&
            sites.All(site => preview.Sites.TryGetValue(site.Key, out var old) && old == site.Value))
            return;

        preview.Sites = sites;
        Dirty(observer, preview);
    }
}
