using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities.Spitter.Globadier;

/// <summary>
/// Stores Globadier's selected projectile and its regenerating stock of globs.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MCXenoGlobadierSystem))]
public sealed partial class MCXenoGlobadierComponent : Component
{
    [DataField(required: true)]
    public Dictionary<string, EntProtoId> Projectiles = new();

    [DataField, AutoNetworkedField]
    public EntProtoId Selected = "MCXenoProjectileGlobadierAcid";

    [DataField, AutoNetworkedField]
    public int Stock = 6;

    [DataField]
    public int Capacity = 6;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextRefill;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public int AcidMines = 6;

    [ViewVariables(VVAccess.ReadWrite), AutoNetworkedField]
    public int GasMines = 3;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextAcidMine;

    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan NextGasMine;
}
