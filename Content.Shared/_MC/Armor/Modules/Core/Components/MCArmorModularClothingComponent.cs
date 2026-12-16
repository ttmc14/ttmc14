using Content.Shared.Whitelist;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Armor.Modules.Core.Components;

/// <summary>
/// Stores the modules installed in a piece of clothing and their granted actions.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCArmorModuleSharedSystem), Other = AccessPermissions.ReadExecute)]
public sealed partial class MCArmorModularClothingComponent : Component
{
    [DataField, AutoNetworkedField]
    public string ContainerId = "mc_armor_modules";

    [DataField]
    public List<MCArmorModuleSlot> Slots = new();

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public EntityUid? CurrentUser;

    [ViewVariables(VVAccess.ReadWrite)]
    public Dictionary<EntityUid, SortedSet<EntityUid>> ModuleActions = new();
}

[DataDefinition, Serializable]
public sealed partial class MCArmorModuleSlot
{
    [DataField(required: true)]
    public string Id = string.Empty;

    [DataField]
    public EntityWhitelist? Whitelist;

    [ViewVariables]
    public EntityUid? Module;
}
