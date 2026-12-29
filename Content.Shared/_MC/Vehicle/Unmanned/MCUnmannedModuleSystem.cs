using Content.Shared._MC.Vehicle.Unmanned.Components;
using Content.Shared.Weapons.Ranged.Events;

namespace Content.Shared._MC.Vehicle.Unmanned;

public sealed partial class MCUnmannedModuleSystem : EntitySystem
{
    [Dependency] private MCUnmannedMountSystem _mounts = null!;

    [SubscribeLocalEvent]
    private void OnShotAttempt(Entity<MCUnmannedModuleComponent> module, ref ShotAttemptedEvent args)
    {
        if (args.Used.Owner != module.Owner)
            return;

        if (!_mounts.TryGetMount(module, out _, out var slot) || !slot.FireControl)
            args.Cancel();
    }
}
