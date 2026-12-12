using System.Numerics;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._MC.Flag;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class MCDeployedFlagComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Range = 4.515f;

    [DataField, AutoNetworkedField]
    public int Strength = 4;

    [DataField, AutoNetworkedField]
    public TimeSpan Duration = TimeSpan.FromSeconds(1.5);

    [DataField, AutoNetworkedField]
    public bool ApplyFocus = true;

    [DataField, AutoNetworkedField]
    public bool ApplyHold = true;

    [DataField, AutoNetworkedField]
    public bool ApplyMove;

    [DataField, AutoNetworkedField]
    public TimeSpan Delay = TimeSpan.FromSeconds(6);

    [DataField, AutoNetworkedField]
    public SoundSpecifier? RaiseStartSound = new SoundPathSpecifier("/Audio/_RMC14/Effects/flag_raising.ogg");

    [DataField, AutoNetworkedField]
    public SoundSpecifier? RaiseEndSound = new SoundPathSpecifier("/Audio/_RMC14/Effects/flag_raised.ogg");

    [DataField, AutoNetworkedField]
    public SoundSpecifier? RaisedCombatSound = null;

    [DataField, AutoNetworkedField]
    public SoundSpecifier? RaisedCombatAlliesSound = null;

    [DataField, AutoNetworkedField]
    public SoundSpecifier? LowerStartSound = new SoundPathSpecifier("/Audio/_RMC14/Effects/flag_lowering.ogg");

    [DataField, AutoNetworkedField]
    public Vector2 DeployOffset = new(0, 0.5f);
}
