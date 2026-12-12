using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared._RMC14.Dropship.Weapon;
using Content.Shared._RMC14.Map;
using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Marines.Orders;
using Content.Shared._RMC14.Sprite;
using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Content.Shared.CombatMode;
using Content.Shared.Coordinates;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._MC.Flag;

public sealed class MCDeployedFlagSystem : EntitySystem
{
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedCombatModeSystem _combatMode = default!;
    [Dependency] private readonly SharedDropshipWeaponSystem _dropshipWeapon = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly EntityLookupSystem _entityLookup = default!;
    [Dependency] private readonly FixtureSystem _fixture = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly GunIFFSystem _gunIFF = default!;
    [Dependency] private readonly SharedMarineOrdersSystem _marineOrders = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedPointLightSystem _pointLight = default!;
    [Dependency] private readonly RMCMapSystem _rmcMap = default!;
    [Dependency] private readonly SharedRMCSpriteSystem _rmcSprite = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private const string DropshipFaction = "FactionMarine";

    public override void Initialize()
    {
        SubscribeLocalEvent<MCFlagComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<MCFlagComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<MCFlagComponent, ActivateInWorldEvent>(OnActivateInWorld);
        SubscribeLocalEvent<MCFlagComponent, MCFlagPlantDoAfterEvent>(OnPlantDoAfter);
        SubscribeLocalEvent<MCFlagComponent, MCFlagRemoveDoAfterEvent>(OnRemoveDoAfter);
        SubscribeLocalEvent<MCFlagComponent, MCFlagRaiseDoAfterEvent>(OnRaiseDoAfter);
        SubscribeLocalEvent<MCFlagComponent, MCFlagLowerDoAfterEvent>(OnLowerDoAfter);
        SubscribeLocalEvent<MCFlagComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAlternativeVerbs);
    }

    private void OnMapInit(Entity<MCFlagComponent> ent, ref MapInitEvent args)
    {
        if (_net.IsServer)
        {
            ent.Comp.Id = _dropshipWeapon.ComputeNextId();
            Dirty(ent);
        }

        UpdateState(ent);
    }

    private void OnUseInHand(Entity<MCFlagComponent> ent, ref UseInHandEvent args)
    {
        if (TryComp(ent, out TransformComponent? xform) && xform.Anchored)
            return;

        if (!TryComp(ent, out MCDeployedFlagComponent? deployed))
            return;

        if (!CanPlantFlagPopup(ent, deployed, args.User, out _))
            return;

        args.Handled = true;
        var ev = new MCFlagPlantDoAfterEvent();
        var doAfter = new DoAfterArgs(EntityManager, args.User, deployed.Delay, ev, ent, ent, ent)
        {
            BreakOnMove = true,
            NeedHand = true,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            _audio.PlayPredicted(deployed.RaiseStartSound, ent, args.User);
    }

    private void OnPlantDoAfter(Entity<MCFlagComponent> ent, ref MCFlagPlantDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;

        if (!TryComp(ent, out MCDeployedFlagComponent? deployed))
            return;

        if (!CanPlantFlagPopup(ent, deployed, args.User, out var target))
            return;

        _transform.SetCoordinates(ent, target.Value);
        _transform.SetLocalRotation(ent, Angle.Zero);
        _transform.AnchorEntity(ent);

        _appearance.SetData(ent, MCFlagVisuals.Planted, true);

        if (deployed.DeployOffset != Vector2.Zero)
            _rmcSprite.SetOffset(ent, deployed.DeployOffset);

        if (_net.IsClient)
            return;

        var sound = deployed.RaiseEndSound;
        if (_combatMode.IsInCombatMode(args.User))
        {
            sound = deployed.RaisedCombatSound;
        }

        _audio.PlayPvs(sound, ent);

        ent.Comp.Mode = FlagMode.Off;
        Dirty(ent);
        UpdateState(ent);
    }

    private void OnActivateInWorld(Entity<MCFlagComponent> flag, ref ActivateInWorldEvent args)
    {
        if (flag.Comp.Mode == FlagMode.Item)
            return;

        if (!TryComp(flag, out MCDeployedFlagComponent? deployed))
            return;

        args.Handled = true;

        var user = args.User;

        switch (flag.Comp.Mode)
        {
            case FlagMode.Off:
                TryRaiseFlag(flag, deployed, user);
                break;
            case FlagMode.On:
                TryLowerFlag(flag, deployed, user);
                break;
        }
    }

    private void TryRaiseFlag(Entity<MCFlagComponent> flag, MCDeployedFlagComponent deployed, EntityUid user)
    {
        var ev = new MCFlagRaiseDoAfterEvent();
        var doAfter = new DoAfterArgs(EntityManager, user, deployed.Delay, ev, flag, target: flag)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            Broadcast = true,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            _audio.PlayPredicted(deployed.RaiseStartSound, flag, user);
    }

    private void TryLowerFlag(Entity<MCFlagComponent> flag, MCDeployedFlagComponent deployed, EntityUid user)
    {
        var ev = new MCFlagLowerDoAfterEvent();
        var doAfter = new DoAfterArgs(EntityManager, user, deployed.Delay, ev, flag, target: flag)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            Broadcast = true,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            _audio.PlayPredicted(deployed.LowerStartSound, flag, user);
    }

    private void OnRaiseDoAfter(Entity<MCFlagComponent> flag, ref MCFlagRaiseDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;

        ref var mode = ref flag.Comp.Mode;
        if (mode != FlagMode.Off)
            return;

        mode = FlagMode.On;

        if (flag.Comp.Id is { } id && _gunIFF.IsInFaction(flag, DropshipFaction))
        {
            var abbreviation = _dropshipWeapon.GetUserAbbreviation(args.User, id);
            _dropshipWeapon.MakeDropshipTarget(flag, abbreviation);
        }

        if (TryComp(flag, out MCDeployedFlagComponent? deployed))
            _audio.PlayPredicted(deployed.RaiseEndSound, flag, args.User);

        Dirty(flag);
        UpdateState(flag);
    }

    private void OnLowerDoAfter(Entity<MCFlagComponent> flag, ref MCFlagLowerDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;

        ref var mode = ref flag.Comp.Mode;
        if (mode != FlagMode.On)
            return;

        mode = FlagMode.Off;

        if (TryComp<DropshipTargetComponent>(flag, out var dropshipTarget))
            _dropshipWeapon.TryRemoveTarget(flag, dropshipTarget);

        Dirty(flag);
        UpdateState(flag);
    }

    private void OnRemoveDoAfter(Entity<MCFlagComponent> ent, ref MCFlagRemoveDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        _transform.Unanchor(ent);
        _hands.TryPickupAnyHand(args.User, ent);
        _appearance.SetData(ent, MCFlagVisuals.Planted, false);
        _rmcSprite.SetOffset(ent, Vector2.Zero);

        ent.Comp.Mode = FlagMode.Item;
        Dirty(ent);
        UpdateState(ent);
    }

    private void OnGetAlternativeVerbs(Entity<MCFlagComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!TryComp(ent, out TransformComponent? transform) || !transform.Anchored)
            return;

        if (!TryComp(ent, out MCDeployedFlagComponent? deployed))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = "Take Down",
            Act = () =>
            {
                var ev = new MCFlagRemoveDoAfterEvent();
                var doAfter = new DoAfterArgs(EntityManager, user, deployed.Delay, ev, ent, ent, ent)
                {
                    BreakOnMove = true,
                    NeedHand = true,
                };

                if (_doAfter.TryStartDoAfter(doAfter))
                    _audio.PlayPredicted(deployed.LowerStartSound, ent, user);
            },
        });
    }

    private bool CanPlantFlagPopup(Entity<MCFlagComponent> ent, MCDeployedFlagComponent deployed, EntityUid user,
        [NotNullWhen(true)] out EntityCoordinates? target)
    {
        target = null;
        if (!TryComp(user, out TransformComponent? userTransform))
            return false;

        var (coords, rot) = _transform.GetMoverCoordinateRotation(user, userTransform);
        target = coords.Offset(rot.ToWorldVec());
        if (_rmcMap.IsTileBlocked(target.Value))
        {
            _popup.PopupClient(
                $"You need a clear, open area to plant the {Name(ent)}, something is blocking the way in front of you!",
                user,
                user,
                PopupType.MediumCaution
            );

            return false;
        }

        return true;
    }

    private void UpdateState(Entity<MCFlagComponent> flag)
    {
        var fixture = flag.Comp.DeployFixture is { } fixtureId && TryComp(flag, out FixturesComponent? fixtures)
            ? _fixture.GetFixtureOrNull(flag, fixtureId, fixtures)
            : null;

        switch (flag.Comp.Mode)
        {
            case FlagMode.Item:
                if (fixture != null)
                    _physics.SetHard(flag, fixture, false);

                _appearance.SetData(flag, FlagLayers.Layer, FlagMode.Item);
                _pointLight.SetEnabled(flag, false);
                break;
            case FlagMode.Off:
                if (fixture != null)
                    _physics.SetHard(flag, fixture, true);

                _appearance.SetData(flag, FlagLayers.Layer, FlagMode.Off);
                _pointLight.SetEnabled(flag, false);
                break;
            case FlagMode.On:
                if (fixture != null)
                    _physics.SetHard(flag, fixture, true);

                _appearance.SetData(flag, FlagLayers.Layer, FlagMode.On);
                _pointLight.SetEnabled(flag, true);
                break;
        }
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<MCFlagComponent, MCDeployedFlagComponent>();
        while (query.MoveNext(out var uid, out var flag, out var deployed))
        {
            if (flag.Mode != FlagMode.On)
                continue;

            var coords = _transform.GetMoverCoordinates(uid);
            foreach (var entity in _entityLookup.GetEntitiesInRange<MarineComponent>(coords, deployed.Range))
            {
                if (_mobState.IsDead(entity))
                    continue;

                if (!IsInSameFaction(uid, entity))
                    continue;

                if (deployed.ApplyFocus)
                    _marineOrders.AddOrder<FocusOrderComponent>(entity, deployed.Strength, deployed.Duration);
                if (deployed.ApplyHold)
                    _marineOrders.AddOrder<HoldOrderComponent>(entity, deployed.Strength, deployed.Duration);
                if (deployed.ApplyMove)
                    _marineOrders.AddOrder<MoveOrderComponent>(entity, deployed.Strength, deployed.Duration);
            }
        }
    }

    private bool IsInSameFaction(EntityUid flag, EntityUid target)
    {
        var factions = new HashSet<EntProtoId<IFFFactionComponent>>();
        if (!_gunIFF.TryGetFactions(flag, factions))
            return false;

        foreach (var faction in factions)
        {
            if (_gunIFF.IsInFaction(target, faction))
                return true;
        }

        return false;
    }
}

public sealed partial class MCFlagPlantDoAfterEvent : SimpleDoAfterEvent { }
public sealed partial class MCFlagRemoveDoAfterEvent : SimpleDoAfterEvent { }
public sealed partial class MCFlagRaiseDoAfterEvent : SimpleDoAfterEvent { }
public sealed partial class MCFlagLowerDoAfterEvent : SimpleDoAfterEvent { }
