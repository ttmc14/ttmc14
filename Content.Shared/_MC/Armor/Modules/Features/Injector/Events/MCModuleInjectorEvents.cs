using Content.Shared.Actions;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._MC.Armor.Modules.Features.Injector.Events;

public sealed partial class MCModuleInjectorTransferActionEvent : InstantActionEvent;

public sealed partial class MCModuleInjectorInjectActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public sealed partial class MCModuleInjectorTransferDoAfterEvent : DoAfterEvent
{
    [DataField]
    public bool Filling;

    /// <inheritdoc/>
    public override DoAfterEvent Clone()
    {
        return new MCModuleInjectorTransferDoAfterEvent { Filling = Filling };
    }
}

/// <summary>
/// Requests an injection from a module's reservoir into its wearer.
/// </summary>
[ByRefEvent]
public readonly record struct MCModuleInjectionRequestedEvent(EntityUid Wearer);
