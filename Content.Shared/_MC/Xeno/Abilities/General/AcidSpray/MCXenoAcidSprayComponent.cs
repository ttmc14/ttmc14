using Content.Shared.Damage;
using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Xeno.Abilities.General.AcidSpray;

/// <summary>
/// Configures the xenonid's linear acid spray.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(MCXenoAcidSpraySystem))]
public sealed partial class MCXenoAcidSprayComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Pool;

    [DataField]
    public int MaxTiles = 8;

    [DataField]
    public TimeSpan Windup = TimeSpan.FromSeconds(0.5);

    [DataField]
    public TimeSpan StepDelay = TimeSpan.FromSeconds(0.2);

    /// <summary>
    /// Damage dealt to barricades and the base damage dealt to razorwire.
    /// </summary>
    [DataField(required: true)]
    public DamageSpecifier StructureDamage = new();

    [DataField]
    public EntProtoId StructureDamageSource = "MCXenoAcidSprayDamageSource";

    [DataField]
    public int RazorwireDamageMultiplier = 2;

    [DataField]
    public Color StructureHitFlashColor = Color.Red;

    [DataField]
    public SoundSpecifier? StructureHitSound = new SoundCollectionSpecifier("XenoAcidSizzle");

    [DataField]
    public Color PreviewColor = new(0.44f, 0.76f, 0.2f, 0.8f);

    [DataField]
    public float PreviewOutlineThickness = 0.1f;

    [DataField]
    public ProtoId<TagPrototype> WallTag = "Wall";

    [DataField]
    public ProtoId<TagPrototype> RazorwireTag = "MCRazorwire";

    [DataField]
    public ProtoId<TagPrototype> ExistingPoolTag = "MCAcidSpray";

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Effects/refill.ogg");
}
