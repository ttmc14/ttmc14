using Content.Shared._MC.Clothing.Harness.Components;

namespace Content.Shared._MC.Clothing.Harness.Events;

/// <summary>
/// Checks whether the tethered item can be caught after its move out of a hand or slot completes.
/// </summary>
internal sealed class MCBeltHarnessCatchEvent(Entity<MCBeltHarnessItemComponent> item, EntityUid wearer)
    : EntityEventArgs
{
    public readonly Entity<MCBeltHarnessItemComponent> Item = item;
    public readonly EntityUid Wearer = wearer;
}
