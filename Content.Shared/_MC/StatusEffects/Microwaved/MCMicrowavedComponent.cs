using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.StatusEffects.Microwaved;

/// <summary>
/// Applies stacking burn damage while the Microwaved status is active.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true)]
[Access(typeof(MCMicrowavedSystem))]
public sealed partial class MCMicrowavedComponent : Component
{
    [ViewVariables(VVAccess.ReadWrite)]
    public TimeSpan TickNext;

    [DataField]
    public TimeSpan TickDelay = TimeSpan.FromSeconds(0.5);

    [DataField]
    [AutoNetworkedField]
    public int Stacks = 1;

    [DataField]
    public int StacksPerApplication = 1;

    [DataField]
    public bool DelayFirstTick;

    [DataField]
    public float HumanDamageMultiplier = 1f;

    [DataField]
    public int MaxStacks = 7;

    [DataField]
    public DamageSpecifier Damage = new()
    {
        DamageDict =
        {
            { "MCBurn", 2 },
        },
    };
}
