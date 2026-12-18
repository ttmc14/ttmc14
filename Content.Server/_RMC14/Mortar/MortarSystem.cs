using System.Numerics;
using Content.Server._RMC14.Dropship;
using Content.Server.Popups;
using Content.Shared._RMC14.Areas;
using Content.Shared._RMC14.Map;
using Content.Shared._RMC14.Mortar;
using Content.Shared._RMC14.Rules;
using Content.Shared._RMC14.Rangefinder;
using Content.Shared.Maps;
using Robust.Server.Containers;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using static Content.Shared.Popups.PopupType;
using Content.Server.Chat.Systems;

namespace Content.Server._RMC14.Mortar;

public sealed class MortarSystem : SharedMortarSystem
{
    [Dependency] private readonly SharedMapSystem _maps = default!;
    [Dependency] private readonly AreaSystem _area = default!;
    [Dependency] private readonly ContainerSystem _container = default!;
    [Dependency] private readonly DropshipSystem _dropship = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly RMCMapSystem _rmcMap = default!;
    [Dependency] private readonly RMCPlanetSystem _rmcPlanet = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly ChatSystem _chat = default!;

    protected override bool CanLoadPopup(
        Entity<MortarComponent> mortar,
        Entity<MortarShellComponent> shell,
        EntityUid user,
        out TimeSpan travelTime,
        out EntityCoordinates impact)
    {
        travelTime = default;
        impact = default;
        if (!HasSkillPopup(mortar, user, false))
            return false;

        if (!mortar.Comp.Deployed)
        {
            _popup.PopupEntity(Loc.GetString("rmc-mortar-not-deployed", ("mortar", mortar)), user, user, SmallCaution);
            return false;
        }

        if (mortar.Comp.IsTargeting)
        {
            _popup.PopupEntity(Loc.GetString("rmc-mortar-targeting", ("mortar", mortar)), user, user, SmallCaution);
            return false;
        }

        var time = _timing.CurTime;
        if (mortar.Comp.LastFiredAt != TimeSpan.Zero && time < mortar.Comp.LastFiredAt + mortar.Comp.FireDelay)
        {
            _popup.PopupEntity(Loc.GetString("rmc-mortar-fire-cooldown", ("mortar", mortar)), user, user, SmallCaution);
            return false;
        }

        var mortarCoordinates = _transform.GetMapCoordinates(mortar);

        // Get target coordinates based on targeting mode
        if (!TryGetTargetCoordinates(mortar, mortarCoordinates, user, out var coordinates))
        {
            return false;
        }

        // Validate target coordinates
        if (!TryResolveImpact(mortar, shell, coordinates, mortarCoordinates, user, out travelTime, out impact))
        {
            return false;
        }

        var scattered = coordinates;
        ApplyRandomOffset(mortar, ref scattered);
        if (scattered != coordinates &&
            TryResolveImpact(mortar, shell, scattered, mortarCoordinates, null, out _, out var scatteredImpact))
        {
            coordinates = scattered;
            impact = scatteredImpact;
        }

        if (shell.Comp.FlightSpeed > 0)
        {
            var distance = Vector2.Distance(coordinates.Position, mortarCoordinates.Position);
            travelTime = TimeSpan.FromSeconds(Math.Max(0.1, distance / shell.Comp.FlightSpeed));
        }

        // Check container capacity
        if (!CheckContainerCapacity(mortar, shell, user))
        {
            return false;
        }

        return true;
    }

    private bool TryGetTargetCoordinates(Entity<MortarComponent> mortar, MapCoordinates mortarCoordinates, EntityUid user, out MapCoordinates coordinates)
    {
        coordinates = default;

        if (mortar.Comp.LaserTargetingMode)
        {
            if (mortar.Comp.LaserTargetCoordinates == null || mortar.Comp.LaserTargetCoordinates == EntityCoordinates.Invalid)
            {
                _popup.PopupEntity(Loc.GetString("rmc-mortar-no-laser-target", ("mortar", mortar)), user, user, SmallCaution);
                return false;
            }

            if (mortar.Comp.LinkedLaserDesignator is not { } laser ||
                !HasComp<ActiveLaserDesignatorComponent>(laser) ||
                !mortar.Comp.LaserTargetCoordinates.Value.IsValid(EntityManager))
            {
                _popup.PopupEntity(Loc.GetString("rmc-mortar-no-laser-designator", ("mortar", mortar)), user, user, SmallCaution);
                return false;
            }

            coordinates = _transform.ToMapCoordinates(mortar.Comp.LaserTargetCoordinates.Value);
            return true;
        }

        // Regular coordinate targeting mode
        var target = mortar.Comp.Target + mortar.Comp.Offset + mortar.Comp.Dial;
        if (target == Vector2i.Zero)
        {
            _popup.PopupEntity(Loc.GetString("rmc-mortar-not-aimed", ("mortar", mortar)), user, user, SmallCaution);
            return false;
        }

        _rmcPlanet.TryGetOffset(mortarCoordinates, out var offset);
        coordinates = new MapCoordinates(target - offset, mortarCoordinates.MapId);
        return true;
    }

    protected override bool ValidateTargetCoordinates(
        Entity<MortarComponent> mortar,
        Entity<MortarShellComponent>? shell,
        MapCoordinates coordinates,
        MapCoordinates mortarCoordinates,
        EntityUid? user,
        out TimeSpan travelTime) =>
        TryResolveImpact(mortar, shell, coordinates, mortarCoordinates, user, out travelTime, out _);

    private bool TryResolveImpact(
        Entity<MortarComponent> mortar,
        Entity<MortarShellComponent>? shell,
        MapCoordinates coordinates,
        MapCoordinates mortarCoordinates,
        EntityUid? user,
        out TimeSpan travelTime,
        out EntityCoordinates tile)
    {
        tile = default;
        travelTime = default;

        if (coordinates.MapId != mortarCoordinates.MapId ||
            !float.IsFinite(coordinates.Position.X) || !float.IsFinite(coordinates.Position.Y))
            return false;

        // Maps and their tile grids need not be the same entity.
        if (!_maps.TryFindGridAt(coordinates, out var grid, out _))
        {
            if (user is { } actor)
            {
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-not-area"), actor, actor, SmallCaution);
            }

            return false;
        }

        tile = _transform.ToCoordinates(grid, coordinates);
        if (_rmcPlanet.IsOnPlanet(tile))
        {
            travelTime = shell?.Comp.TravelDelay ?? default;
        }
        else
        {
            if (!_dropship.AnyHijacked())
            {
                if (user != null)
                    _popup.PopupEntity(Loc.GetString("rmc-mortar-bad-idea"), user.Value, user.Value, SmallCaution);
                return false;
            }

            travelTime = shell?.Comp.WarshipTravelDelay ?? default;
        }

        // Check range
        var distance = (mortarCoordinates.Position - coordinates.Position).Length();
        if (distance < mortar.Comp.MinimumRange)
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-too-close"), user.Value, user.Value, SmallCaution);
            return false;
        }

        if (distance > mortar.Comp.MaximumRange)
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-too-far"), user.Value, user.Value, SmallCaution);
            return false;
        }

        // Check tile validity
        if (!_rmcMap.TryGetTileDef(tile, out var def) ||
            def.ID == ContentTileDefinition.SpaceID)
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-not-area"), user.Value, user.Value, SmallCaution);
            return false;
        }

        // Check area validity
        if (!_area.TryGetArea(tile, out var area, out _))
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-not-area"), user.Value, user.Value, SmallCaution);
            return false;
        }

        if (area.Value.Comp.LandingZone)
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-is-lz"), user.Value, user.Value, SmallCaution);
            return false;
        }

        if (!_area.CanMortarFire(tile))
        {
            if (user != null)
                _popup.PopupEntity(Loc.GetString("rmc-mortar-target-covered"), user.Value, user.Value, SmallCaution);
            return false;
        }

        return true;
    }

    private void ApplyRandomOffset(Entity<MortarComponent> mortar, ref MapCoordinates coordinates)
    {
        // Don't apply random offset for laser targeting mode - it should be precise
        if (mortar.Comp.LaserTargetingMode)
            return;

        if (mortar.Comp.FireRandomOffset is { Length: > 0 } fireRandomOffset)
        {
            var xDeviation = _random.Pick(fireRandomOffset);
            var yDeviation = _random.Pick(fireRandomOffset);
            coordinates = coordinates.Offset(new Vector2(xDeviation, yDeviation));
        }
    }

    private bool CheckContainerCapacity(Entity<MortarComponent> mortar, Entity<MortarShellComponent> shell, EntityUid user)
    {
        if (_container.TryGetContainer(mortar, mortar.Comp.ContainerId, out var container) &&
            !_container.CanInsert(shell, container))
        {
            _popup.PopupClient(Loc.GetString("rmc-mortar-cant-insert", ("shell", shell), ("mortar", mortar)), user, user, SmallCaution);
            return false;
        }

        return true;
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var mortars = EntityQueryEnumerator<MortarComponent>();
        while (mortars.MoveNext(out var mortarUid, out var mortar))
        {
            if (mortar.Deployed && mortar.LaserTargetingMode && !mortar.IsTargeting &&
                mortar.LaserTargetCoordinates is null && mortar.LinkedLaserDesignator is { } laser &&
                TryComp(laser, out ActiveLaserDesignatorComponent? designator) &&
                designator.Target is { } target && HasComp<LaserDesignatorTargetComponent>(target))
            {
                TryUpdateLaserTarget((mortarUid, mortar), _transform.GetMoverCoordinates(target),
                    true, mortar.LaserTargetDelay != TimeSpan.Zero);
            }

            if (mortar.NeedAnnouncement)
            {
                bool validCoordinates = false;

                if (mortar.LaserTargetCoordinates != null)
                    validCoordinates = ValidateTargetCoordinates((mortarUid, mortar), null, _transform.ToMapCoordinates(mortar.LaserTargetCoordinates.Value), _transform.GetMapCoordinates(mortarUid), null, out _);

                LocId message = validCoordinates ? "rmc-mortar-beeping" : "rmc-mortar-beeping-warning";

                _chat.TrySendInGameICMessage(mortarUid, Loc.GetString(message), InGameICChatType.Emote, false, ignoreActionBlocker: true);
                mortar.NeedAnnouncement = false;
                Dirty(mortarUid, mortar);
            }
        }
    }
}
