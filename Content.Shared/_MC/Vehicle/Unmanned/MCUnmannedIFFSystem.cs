using Content.Shared._MC.MarkerEye.Events;
using Content.Shared._MC.Vehicle.Unmanned.Components;
using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Robust.Shared.Analyzers;
using Robust.Shared.Network;

namespace Content.Shared._MC.Vehicle.Unmanned;

/// <summary>
/// Copies the operator's IFF channels when remote control begins and clears them on release.
/// </summary>
public sealed partial class MCUnmannedIFFSystem : EntitySystem
{
    [Dependency] private INetManager _net = null!;
    [Dependency] private GunIFFSystem _iff = null!;

    [SubscribeLocalEvent]
    private void OnControlChanged(Entity<MCUnmannedIFFComponent> vehicle, ref MCMarkerEyeControlChangedEvent args)
    {
        if (_net.IsClient)
            return;

        Dirty(vehicle);

        if (args.Active)
        {
            _iff.TryGetFactions(args.Operator, vehicle.Comp.Factions);
            return;
        }

        vehicle.Comp.Factions.Clear();
    }

    [SubscribeLocalEvent]
    private void OnGetFactions(Entity<MCUnmannedIFFComponent> vehicle, ref GetIFFFactionEvent args) =>
        args.Factions.UnionWith(vehicle.Comp.Factions);
}
