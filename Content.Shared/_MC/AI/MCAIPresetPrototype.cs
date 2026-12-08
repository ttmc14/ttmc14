using Content.Shared._MC.AI.Modules;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom.Prototype.Array;

namespace Content.Shared._MC.AI;

/// <summary>
/// A reusable set of named GOAP modules. Derived presets can override individual fields by entry name.
/// </summary>
[Prototype("mcAIPreset")]
public sealed partial class MCAIPresetPrototype : IPrototype, IInheritingPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    [ParentDataField(typeof(AbstractPrototypeIdArraySerializer<MCAIPresetPrototype>))]
    public string[]? Parents { get; private set; }

    [AbstractDataField, NeverPushInheritance]
    public bool Abstract { get; private set; }

    [DataField(required: true, serverOnly: true), AlwaysPushInheritance]
    public MCAIPresetModules Modules = new();
}

[DataDefinition]
public sealed partial class MCAIPresetModules
{
    [DataField]
    public Dictionary<string, MCGoal> Goals = [];

    [DataField]
    public Dictionary<string, MCAISensorInternal> Sensors = [];

    [DataField]
    public Dictionary<string, MCAIActionInternal> Actions = [];
}
