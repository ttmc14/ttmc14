using System.Linq;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.AI;

/// <summary>
/// Sends hive job markers or the full debug layout to the controlling player.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCAIBasePreviewSystem))]
public sealed partial class MCAIBasePreviewComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public Dictionary<NetCoordinates, EntProtoId> Sites = [];

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public bool FullLayout;
}

public sealed class MCAIBasePreviewSystem : EntitySystem
{
    /// <summary>
    /// Publishes a changed construction plan to this observer.
    /// </summary>
    public void SetSites(EntityUid observer, Dictionary<NetCoordinates, EntProtoId> sites, bool fullLayout = false)
    {
        var preview = EnsureComp<MCAIBasePreviewComponent>(observer);
        if (preview.FullLayout == fullLayout && preview.Sites.Count == sites.Count &&
            sites.All(site => preview.Sites.TryGetValue(site.Key, out var old) && old == site.Value))
            return;

        preview.FullLayout = fullLayout;
        preview.Sites = sites;
        Dirty(observer, preview);
    }
}
