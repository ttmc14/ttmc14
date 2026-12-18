using Content.Shared._MC.Audio;
using Content.Shared._MC.Weapon.Events;
using Content.Shared._RMC14.Areas;
using Content.Shared._RMC14.Camera;
using Content.Shared._RMC14.CameraShake;
using Content.Shared._RMC14.Chat;
using Content.Shared._RMC14.Explosion;
using Content.Shared._RMC14.Extensions;
using Content.Shared._RMC14.Map;
using Content.Shared._RMC14.Marines.Skills;
using Content.Shared._RMC14.Rangefinder;
using Content.Shared._RMC14.Rules;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.ActionBlocker;
using Content.Shared.Administration.Logs;
using Content.Shared.Chat;
using Content.Shared.Construction.Components;
using Content.Shared.Coordinates;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared._RMC14.Mortar;

public abstract class SharedMortarSystem : EntitySystem
{
    [Dependency] private readonly ActionBlockerSystem _blocker = default!;
    [Dependency] private readonly MCGunshotAudioSystem _gunshotAudio = default!;
    [Dependency] private readonly ISharedAdminLogManager _adminLogs = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly AreaSystem _area = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly FixtureSystem _fixture = default!;
    [Dependency] private readonly MetaDataSystem _metaData = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly ISharedPlayerManager _player = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedCMChatSystem _rmcChat = default!;
    [Dependency] private readonly SharedRMCExplosionSystem _rmcExplosion = default!;
    [Dependency] private readonly RMCCameraShakeSystem _rmcCameraShake = default!;
    [Dependency] private readonly RMCMapSystem _rmcMap = default!;
    [Dependency] private readonly RMCPlanetSystem _rmcPlanet = default!;
    [Dependency] private readonly SkillsSystem _skills = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;


    private const string ChamberId = "mc_artillery_chamber";

    private EntityQuery<TransformComponent> _transformQuery;

    public override void Initialize()
    {
        _transformQuery = GetEntityQuery<TransformComponent>();

        SubscribeLocalEvent<MortarComponent, UseInHandEvent>(OnMortarUseInHand, before: [typeof(ActivatableUISystem)]);
        SubscribeLocalEvent<MortarComponent, DeployMortarDoAfterEvent>(OnMortarDeployDoAfter);
        SubscribeLocalEvent<MortarComponent, TargetMortarDoAfterEvent>(OnMortarTargetDoAfter);
        SubscribeLocalEvent<MortarComponent, DialMortarDoAfterEvent>(OnMortarDialDoAfter);
        SubscribeLocalEvent<MortarComponent, InteractUsingEvent>(OnMortarInteractUsing);
        SubscribeLocalEvent<MortarComponent, LoadMortarShellDoAfterEvent>(OnMortarLoadDoAfter);
        SubscribeLocalEvent<MortarComponent, UnanchorAttemptEvent>(OnMortarUnanchorAttempt);
        SubscribeLocalEvent<MortarComponent, AnchorStateChangedEvent>(OnMortarAnchorStateChanged);
        SubscribeLocalEvent<MortarComponent, ExaminedEvent>(OnMortarExamined);
        SubscribeLocalEvent<MortarComponent, ActivatableUIOpenAttemptEvent>(OnMortarActivatableUIOpenAttempt);
        SubscribeLocalEvent<MortarComponent, CombatModeShouldHandInteractEvent>(OnMortarShouldInteract);
        SubscribeLocalEvent<MortarComponent, DestructionEventArgs>(OnMortarDestruction);
        SubscribeLocalEvent<MortarComponent, BeforeDamageChangedEvent>(OnMortarBeforeDamageChanged);
        SubscribeLocalEvent<MortarComponent, LinkMortarLaserDesignatorDoAfterEvent>(OnMortarLinkLaserDesignatorDoAfter);
        SubscribeLocalEvent<MortarComponent, GetVerbsEvent<AlternativeVerb>>(OnGetMortarVerbs);
        SubscribeLocalEvent<MortarComponent, MortarLaserTargetUpdateDoAfterEvent>(OnMortarLaserTargetUpdateDoAfter);
        SubscribeLocalEvent<MortarComponent, DoAfterAttemptEvent<MortarLaserTargetUpdateDoAfterEvent>>(OnMortarLaserTargetUpdateAttempt);

        SubscribeLocalEvent<ActivateMortarShellOnSpawnComponent, MapInitEvent>(OnMortarExplosionOnSpawn);

        SubscribeLocalEvent<MortarCameraShellComponent, MortarShellLandEvent>(OnMortarCameraShellLand);
        SubscribeLocalEvent<ActiveLaserDesignatorComponent, ComponentShutdown>(OnActiveLaserDesignatorShutdown);
        SubscribeLocalEvent<RangefinderComponent, ComponentShutdown>(OnRangefinderShutdown);

        Subs.BuiEvents<MortarComponent>(MortarUiKey.Key,
            subs =>
            {
                subs.Event<MortarFireMsg>(OnFireRequest);
                subs.Event<MortarTargetBuiMsg>(OnMortarTargetBui);
                subs.Event<MortarDialBuiMsg>(OnMortarDialBui);
                subs.Event<MortarViewCamerasMsg>(OnMortarViewCameras);
            });
    }

    private void OnMortarBeforeDamageChanged(Entity<MortarComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (!ent.Comp.Deployed) // cannot destroy in item form
            args.Cancelled = true;
    }

    private void OnMortarDestruction(Entity<MortarComponent> mortar, ref DestructionEventArgs args)
    {
        if (!mortar.Comp.Deployed || _net.IsClient)
            return;

        SpawnAtPosition(mortar.Comp.Drop, mortar.Owner.ToCoordinates());
    }

    private void OnMortarUseInHand(Entity<MortarComponent> mortar, ref UseInHandEvent args)
    {
        args.Handled = true;
        DeployMortar(mortar, args.User);
    }

    private void OnMortarDeployDoAfter(Entity<MortarComponent> mortar, ref DeployMortarDoAfterEvent args)
    {
        var user = args.User;
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        if (mortar.Comp.Deployed)
            return;

        if (!CanDeployPopup(mortar, user))
            return;

        mortar.Comp.Deployed = true;
        Dirty(mortar);

        if (_fixture.GetFixtureOrNull(mortar, mortar.Comp.FixtureId) is { } fixture)
            _physics.SetHard(mortar, fixture, true);

        _appearance.SetData(mortar, MortarVisualLayers.State, MortarVisuals.Deployed);

        var xform = Transform(mortar);
        var coordinates = _transform.GetMoverCoordinates(mortar, xform);
        var rotation = Transform(user).LocalRotation.GetCardinalDir().ToAngle();
        _transform.SetCoordinates(mortar, xform, coordinates, rotation);
        _transform.AnchorEntity((mortar, xform));

        if (!_rmcPlanet.IsOnPlanet(coordinates))
            _popup.PopupClient(Loc.GetString("rmc-mortar-deploy-end-not-planet"), user, user, PopupType.MediumCaution);

        _audio.PlayPredicted(mortar.Comp.DeploySound, mortar, user);
    }

    private void OnMortarTargetDoAfter(Entity<MortarComponent> mortar, ref TargetMortarDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        var user = args.User;
        var selfMsg = Loc.GetString("rmc-mortar-target-finish-self", ("mortar", mortar));
        var othersMsg = Loc.GetString("rmc-mortar-target-finish-others", ("user", user), ("mortar", mortar));
        _popup.PopupPredicted(selfMsg, othersMsg, user, user);
        if (_net.IsClient)
            return;

        var target = args.Vector;
        var position = _transform.GetMapCoordinates(mortar).Position;
        var offset = target;
        if (_rmcPlanet.TryGetOffset(_transform.GetMapCoordinates(mortar.Owner), out var planetOffset))
            offset -= planetOffset;

        mortar.Comp.Target = target;

        var tilesPer = mortar.Comp.TilesPerOffset;
        var xOffset = (int) Math.Floor(Math.Abs(offset.X - position.X) / tilesPer);
        var yOffset = (int) Math.Floor(Math.Abs(offset.Y - position.Y) / tilesPer);
        mortar.Comp.Offset = (_random.Next(-xOffset, xOffset + 1), _random.Next(-yOffset, yOffset + 1));

        Dirty(mortar);
    }

    private void OnMortarDialDoAfter(Entity<MortarComponent> mortar, ref DialMortarDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        mortar.Comp.Dial = args.Vector;
        Dirty(mortar);

        var user = args.User;
        var selfMsg = Loc.GetString("rmc-mortar-dial-finish-self", ("mortar", mortar));
        var othersMsg = Loc.GetString("rmc-mortar-dial-finish-others", ("user", user), ("mortar", mortar));
        _popup.PopupPredicted(selfMsg, othersMsg, user, user);
    }

    private void OnMortarInteractUsing(Entity<MortarComponent> mortar, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        var used = args.Used;
        var user = args.User;

        // Check if the used item is a laser designator
        if (TryComp(used, out RangefinderComponent? rangefinder) && rangefinder.CanDesignate)
        {
            // Check if mortar is in laser targeting mode
            if (mortar.Comp.LaserTargetingMode)
            {
                args.Handled = true;
                // If in laser mode, try to link the designator
                TryStartLinkLaserDesignator(mortar, used, user);
                return;
            }
        }

        // Check if the used item is a mortar shell
        if (TryComp(used, out MortarShellComponent? shell))
        {
            args.Handled = true;
            if (!CanChamber(mortar, (used, shell), user))
                return;

            var ev = new LoadMortarShellDoAfterEvent();
            var delay = mortar.Comp.ReloadTime ?? shell.LoadDelay;
            var doAfter = new DoAfterArgs(EntityManager, user, delay, ev, mortar, mortar, used)
            {
                BreakOnMove = true,
                BreakOnHandChange = true,
                ForceVisible = true,
            };

            if (_doAfter.TryStartDoAfter(doAfter))
            {
                var selfMsg = Loc.GetString("rmc-mortar-shell-load-start-self", ("mortar", mortar), ("shell", used));
                var othersMsg = Loc.GetString("rmc-mortar-shell-load-start-others",
                    ("user", user),
                    ("mortar", mortar),
                    ("shell", used));
                _popup.PopupPredicted(selfMsg, othersMsg, mortar, user);

                if (_net.IsServer)
                    _audio.PlayPvs(mortar.Comp.ReloadSound, mortar);
            }
        }
    }

    private void OnMortarLoadDoAfter(Entity<MortarComponent> mortar, ref LoadMortarShellDoAfterEvent args)
    {
        var user = args.User;
        if (args.Cancelled || args.Handled || args.Used is not { } shellId)
            return;

        args.Handled = true;
        if (_net.IsClient)
            return;

        if (!TryComp(shellId, out MortarShellComponent? shell))
            return;

        if (!CanOperate(mortar, user) || !_hands.IsHolding(user, shellId) ||
            !CanChamber(mortar, (shellId, shell), user))
            return;

        if (mortar.Comp.Capacity == 0)
        {
            TryLaunch(mortar, (shellId, shell), user, TimeSpan.Zero);
            return;
        }

        var chamber = _container.EnsureContainer<Container>(mortar, ChamberId);
        if (!_container.Insert(shellId, chamber))
            return;

        _popup.PopupEntity(Loc.GetString("mc-artillery-loaded",
            ("count", chamber.ContainedEntities.Count), ("max", mortar.Comp.Capacity)), user, user);
    }

    private bool CanChamber(Entity<MortarComponent> mortar, Entity<MortarShellComponent> shell, EntityUid user)
    {
        if (!mortar.Comp.Deployed || !Transform(mortar).Anchored || HasComp<XenoComponent>(user) ||
            HasComp<ActiveMortarShellComponent>(shell) || !HasSkillPopup(mortar, user, false))
            return false;

        if (!AcceptsShell(mortar.Comp.Caliber, shell.Comp.Caliber))
        {
            _popup.PopupClient(Loc.GetString("mc-artillery-caliber"), user, user);
            return false;
        }

        if (mortar.Comp.Capacity == 0)
            return true;

        if (!_container.TryGetContainer(mortar, ChamberId, out var chamber) ||
            chamber.ContainedEntities.Count < mortar.Comp.Capacity)
            return true;

        _popup.PopupClient(Loc.GetString("mc-artillery-full"), user, user);
        return false;
    }

    /// <summary>
    /// Checks ammunition compatibility, including the common illumination round.
    /// </summary>
    public static bool AcceptsShell(MortarCaliber weapon, MortarCaliber shell) =>
        weapon == shell || shell == MortarCaliber.Flare &&
        weapon is MortarCaliber.Standard or MortarCaliber.Knee or MortarCaliber.Howitzer;

    private void OnFireRequest(Entity<MortarComponent> mortar, ref MortarFireMsg args) =>
        FireSalvo(mortar, args.Actor);

    private bool CanOperate(Entity<MortarComponent> mortar, EntityUid user) =>
        mortar.Comp.Deployed && Transform(mortar).Anchored && !HasComp<XenoComponent>(user) &&
        _blocker.CanInteract(user, mortar.Owner) && _interaction.InRangeUnobstructed(user, mortar.Owner);

    private void Unload(Entity<MortarComponent> mortar, EntityUid user)
    {
        if (_net.IsClient || !CanOperate(mortar, user) || !HasSkillPopup(mortar, user, false) ||
            !_container.TryGetContainer(mortar, ChamberId, out var chamber) || chamber.ContainedEntities.Count == 0)
            return;

        _container.Remove(chamber.ContainedEntities[^1], chamber);
    }

    private void FireSalvo(Entity<MortarComponent> mortar, EntityUid user)
    {
        if (_net.IsClient || mortar.Comp.Capacity <= 0 || !CanOperate(mortar, user))
            return;

        if (!_container.TryGetContainer(mortar, ChamberId, out var chamber) || chamber.ContainedEntities.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("mc-artillery-empty"), user, user);
            return;
        }

        var count = Math.Min(mortar.Comp.SalvoSize, chamber.ContainedEntities.Count);
        var fired = 0;
        while (fired < count && chamber.ContainedEntities.Count > 0)
        {
            var id = chamber.ContainedEntities[0];
            if (!TryComp(id, out MortarShellComponent? shell) || HasComp<ActiveMortarShellComponent>(id) ||
                !AcceptsShell(mortar.Comp.Caliber, shell.Caliber) ||
                !TryLaunch(mortar, (id, shell), user, mortar.Comp.ShotInterval * fired))
                break;

            fired++;
        }

        if (fired > 0)
        {
            mortar.Comp.LastFiredAt = _timing.CurTime + mortar.Comp.ShotInterval * (fired - 1);
            Dirty(mortar);
        }
    }

    private bool TryLaunch(
        Entity<MortarComponent> mortar,
        Entity<MortarShellComponent> round,
        EntityUid user,
        TimeSpan delay)
    {
        if (!CanLoadPopup(mortar, round, user, out var travelTime, out var coordinates))
            return false;

        var shellId = round.Owner;
        var shell = round.Comp;
        var container = _container.EnsureContainer<Container>(mortar, mortar.Comp.ContainerId);
        if (!_container.Insert(shellId, container))
            return false;

        _adminLogs.Add(LogType.RMCMortar, LogImpact.High,
            $"Mortar {ToPrettyString(mortar)} shell {ToPrettyString(shellId)} " +
            $"shot by {ToPrettyString(user)} aimed at {coordinates}");

        var time = _timing.CurTime + delay;
        if (mortar.Comp.Capacity == 0)
        {
            mortar.Comp.LastFiredAt = time;
            Dirty(mortar);
        }

        // Keep every impact audible, but avoid stacking two popups per rocket on nearby players.
        var suppressPopup = delay != TimeSpan.Zero && mortar.Comp.Caliber == MortarCaliber.Rocket;
        var active = new ActiveMortarShellComponent
        {
            WarnRange = suppressPopup ? 0 : 15,
            ImpactWarned = suppressPopup,
            Launcher = mortar.Owner,
            LaunchAt = time,
            Coordinates = coordinates,
            WarnAt = time + travelTime,
            ImpactWarnAt = time + travelTime + shell.ImpactWarningDelay,
            LandAt = time + travelTime + shell.ImpactDelay,
        };

        AddComp(shellId, active, true);
        var scheduled = new MCOrdnanceScheduledEvent(shellId, active.Coordinates, active.LandAt);
        RaiseLocalEvent(shellId, ref scheduled);

        if (delay == TimeSpan.Zero)
        {
            var message = Loc.GetString("rmc-mortar-shell-fire", ("mortar", mortar));
            _popup.PopupEntity(message, mortar, PopupType.MediumCaution);
        }

        return true;
    }

    private void PlayDischarge(Entity<MortarComponent> mortar)
    {
        var filter = Filter.Pvs(mortar);
        _gunshotAudio.MarkGunshot(_audio.PlayPvs(mortar.Comp.FireSound, mortar));

        var ev = new MortarFiredEvent(GetNetEntity(mortar));
        RaiseNetworkEvent(ev, filter);

        var mapPos = _transform.ToMapCoordinates(mortar.Owner.ToCoordinates());
        var discharged = new MCWeaponDischargedEvent(mapPos);
        RaiseLocalEvent(mortar, ref discharged);
        var shakeFilter = Filter.Empty().AddInRange(mapPos, 7);
        foreach (var recipient in shakeFilter.Recipients)
        {
            if (recipient.AttachedEntity is not { } player)
                continue;

            _rmcCameraShake.ShakeCamera(player, 3, 1);
        }
    }

    private void OnMortarUnanchorAttempt(Entity<MortarComponent> mortar, ref UnanchorAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (mortar.Comp.LastFiredAt > _timing.CurTime ||
            (_container.TryGetContainer(mortar, ChamberId, out var chamber) && chamber.ContainedEntities.Count > 0) ||
            !HasSkillPopup(mortar, args.User, true))
            args.Cancel();
    }

    private void OnMortarAnchorStateChanged(Entity<MortarComponent> mortar, ref AnchorStateChangedEvent args)
    {
        if (args.Anchored)
            return;

        mortar.Comp.Deployed = false;
        Dirty(mortar);

        if (_fixture.GetFixtureOrNull(mortar, mortar.Comp.FixtureId) is { } fixture)
            _physics.SetHard(mortar, fixture, false);

        _appearance.SetData(mortar, MortarVisualLayers.State, MortarVisuals.Item);
    }

    private void OnMortarExamined(Entity<MortarComponent> ent, ref ExaminedEvent args)
    {
        if (HasComp<XenoComponent>(args.Examiner))
            return;

        using (args.PushGroup(nameof(MortarComponent)))
        {
            args.PushMarkup(Loc.GetString("rmc-mortar-less-accurate-with-range"));
            args.PushMarkup(Loc.GetString(ent.Comp.LaserTargetingMode ? "rmc-mortar-in-laser-mode" : "rmc-mortar-in-coordinates-mode", ("mortar", ent)));

            if (ent.Comp.Deployed && ent.Comp.LaserTargetingMode && ent.Comp.LinkedLaserDesignator != null && ent.Comp.LaserTargetCoordinates != null)
                args.PushMarkup(Loc.GetString("rmc-mortar-laser-aimed", ("mortar", ent)));

            args.PushMarkup(Loc.GetString("rmc-mortar-toggle-mode-hint"));
        }
    }

    private void OnMortarActivatableUIOpenAttempt(Entity<MortarComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!ent.Comp.Deployed)
            args.Cancel();
    }

    private void OnMortarShouldInteract(Entity<MortarComponent> ent, ref CombatModeShouldHandInteractEvent args)
    {
        args.Cancelled = true;
    }

    private void OnMortarCameraShellLand(Entity<MortarCameraShellComponent> ent, ref MortarShellLandEvent args)
    {
        _audio.PlayPvs(ent.Comp.Sound, args.Coordinates);

        var anchored = _rmcMap.GetAnchoredEntitiesEnumerator(args.Coordinates);
        while (anchored.MoveNext(out var uid))
        {
            if (HasComp<MortarCameraComponent>(uid))
                QueueDel(uid);
        }

        var coords = _transform.ToMapCoordinates(args.Coordinates);
        Spawn(ent.Comp.Flare, coords);
        var camera = Spawn(ent.Comp.Camera, coords);

        if (_rmcPlanet.TryGetOffset(coords, out var offset))
            coords = coords.Offset(offset);

        var (x, y) = coords.Position;
        _metaData.SetEntityName(camera, Loc.GetString("rmc-mortar-camera-name", ("x", (int) x), ("y", (int) y)));
    }

    private void OnMortarTargetBui(Entity<MortarComponent> mortar, ref MortarTargetBuiMsg args)
    {
        if (mortar.Comp.LaserTargetingMode)
        {
            _popup.PopupPredictedCursor(Loc.GetString("rmc-mortar-dial-coordinates", ("mortar", mortar)), args.Actor, PopupType.SmallCaution);
            return;
        }

        args.Target.X.Cap(mortar.Comp.MaxTarget);
        args.Target.Y.Cap(mortar.Comp.MaxTarget);

        var user = args.Actor;
        var ev = new TargetMortarDoAfterEvent(args.Target);
        var doAfter = new DoAfterArgs(EntityManager, user, mortar.Comp.TargetDelay, ev, mortar)
        {
            BreakOnMove = true,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
        {
            var selfMsg = Loc.GetString("rmc-mortar-target-start-self", ("mortar", mortar));
            var othersMsg = Loc.GetString("rmc-mortar-target-start-others", ("user", user), ("mortar", mortar));
            _popup.PopupPredicted(selfMsg, othersMsg, user, user);
        }
    }

    private void OnMortarDialBui(Entity<MortarComponent> mortar, ref MortarDialBuiMsg args)
    {
        if (mortar.Comp.LaserTargetingMode)
        {
            _popup.PopupPredictedCursor(Loc.GetString("rmc-mortar-dial-coordinates", ("mortar", mortar)), args.Actor, PopupType.SmallCaution);
            return;
        }

        args.Target.X.Cap(mortar.Comp.MaxDial);
        args.Target.Y.Cap(mortar.Comp.MaxDial);

        var user = args.Actor;
        var ev = new DialMortarDoAfterEvent(args.Target);
        var doAfter = new DoAfterArgs(EntityManager, user, mortar.Comp.TargetDelay, ev, mortar)
        {
            BreakOnMove = true,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
        {
            var selfMsg = Loc.GetString("rmc-mortar-dial-start-self", ("mortar", mortar));
            var othersMsg = Loc.GetString("rmc-mortar-dial-start-others", ("user", user), ("mortar", mortar));
            _popup.PopupPredicted(selfMsg, othersMsg, user, user);
        }
    }

    private void OnMortarViewCameras(Entity<MortarComponent> ent, ref MortarViewCamerasMsg args)
    {
        _ui.OpenUi(ent.Owner, RMCCameraUiKey.Key, args.Actor);
    }

    private void DeployMortar(Entity<MortarComponent> mortar, EntityUid user)
    {
        if (mortar.Comp.Deployed)
            return;

        if (!CanDeployPopup(mortar, user))
            return;

        var ev = new DeployMortarDoAfterEvent();
        var args = new DoAfterArgs(EntityManager, user, mortar.Comp.DeployDelay, ev, mortar)
        {
            BreakOnMove = true,
            BreakOnHandChange = true,
        };

        if (_doAfter.TryStartDoAfter(args))
            _popup.PopupClient(Loc.GetString("rmc-mortar-deploy-start", ("mortar", mortar)), user, user);
    }

    protected bool HasSkillPopup(Entity<MortarComponent> mortar, EntityUid user, bool predicted)
    {
        if (_skills.HasSkills(user, mortar.Comp.Skill))
            return true;

        var msg = Loc.GetString("rmc-skills-no-training", ("target", mortar));
        if (predicted)
            _popup.PopupClient(msg, user, user, PopupType.SmallCaution);
        else
            _popup.PopupEntity(msg, user, user, PopupType.SmallCaution);

        return false;
    }

    private bool CanDeployPopup(Entity<MortarComponent> mortar, EntityUid user)
    {
        if (!HasSkillPopup(mortar, user, true))
            return false;

        if (!_area.CanMortarPlacement(user.ToCoordinates()))
        {
            _popup.PopupClient(Loc.GetString("rmc-mortar-covered", ("mortar", mortar)), user, user, PopupType.SmallCaution);
            return false;
        }

        return true;
    }

    protected virtual bool CanLoadPopup(
        Entity<MortarComponent> mortar,
        Entity<MortarShellComponent> shell,
        EntityUid user,
        out TimeSpan travelTime,
        out EntityCoordinates coordinates)
    {
        travelTime = default;
        coordinates = default;
        return false;
    }

    protected virtual bool ValidateTargetCoordinates(
        Entity<MortarComponent> mortar,
        Entity<MortarShellComponent>? shell,
        MapCoordinates coordinates,
        MapCoordinates mortarCoordinates,
        EntityUid? user,
        out TimeSpan travelTime)
    {
        travelTime = default;
        return false;
    }


    /// <summary>
    /// Warns nearby players about incoming ordnance on their map.
    /// </summary>
    public void PopupWarning(MapCoordinates coordinates, float range, LocId warning, LocId warningAbove, bool chat = false)
    {
        foreach (var session in _player.NetworkedSessions)
        {
            if (session.AttachedEntity is not { } recipient ||
                !_transformQuery.TryComp(recipient, out var xform) ||
                xform.MapID != coordinates.MapId)
            {
                continue;
            }

            var sessionCoordinates = _transform.GetMapCoordinates(xform);
            var distanceVec = coordinates.Position - sessionCoordinates.Position;
            var distanceSquared = distanceVec.LengthSquared();
            if (distanceSquared > range * range)
                continue;

            var direction = distanceVec.GetDir().ToString().ToUpperInvariant();
            var msg = distanceSquared < 1
                ? Loc.GetString(warningAbove)
                : Loc.GetString(warning, ("direction", direction));
            _popup.PopupEntity(msg, recipient, recipient, PopupType.LargeCaution);

            if (chat)
            {
                msg = $"[bold][font size=24][color=red]\n{msg}\n[/color][/font][/bold]";
                _rmcChat.ChatMessageToOne(ChatChannel.Radio, msg, msg, default, false, session.Channel);
            }
        }
    }

    private void OnMortarExplosionOnSpawn(Entity<ActivateMortarShellOnSpawnComponent> explosion, ref MapInitEvent args)
    {
        if (_net.IsClient || !TryComp(explosion, out MortarShellComponent? shell))
            return;

        var coords = _transform.GetMapCoordinates(explosion);
        if (coords.MapId == MapId.Nullspace)
            return;

        var time = _timing.CurTime;

        var active = new ActiveMortarShellComponent
        {
            Coordinates = _transform.ToCoordinates(coords),
            WarnAt = time + shell.TravelDelay,
            ImpactWarnAt = time + shell.TravelDelay + shell.ImpactWarningDelay,
            LandAt = time + shell.TravelDelay + shell.ImpactDelay,
        };

        AddComp(explosion, active, true);
        var scheduled = new MCOrdnanceScheduledEvent(explosion, active.Coordinates, active.LandAt);
        RaiseLocalEvent(explosion, ref scheduled);
    }

    /// <inheritdoc/>
    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var time = _timing.CurTime;
        var shells = EntityQueryEnumerator<ActiveMortarShellComponent>();
        while (shells.MoveNext(out var uid, out var active))
        {
            if (time < active.LaunchAt || active.Launcher is null && time < active.WarnAt)
                continue;

            if (!active.Coordinates.IsValid(EntityManager))
            {
                QueueDel(uid);
                continue;
            }

            if (active.Launcher is { } launcher)
            {
                active.Launcher = null;
                if (TryComp(launcher, out MortarComponent? weapon))
                {
                    PlayDischarge((launcher, weapon));
                }
            }

            if (!active.Warned && time >= active.WarnAt)
            {
                active.Warned = true;
                Dirty(uid, active);
                if (active.WarnRange > 0)
                {
                    PopupWarning(_transform.ToMapCoordinates(active.Coordinates),
                        active.WarnRange,
                        "rmc-mortar-shell-warning",
                        "rmc-mortar-shell-warning-above");
                }

                _audio.PlayPvs(active.WarnSound, active.Coordinates);
            }

            if (!active.ImpactWarned && time >= active.ImpactWarnAt)
            {
                active.ImpactWarned = true;
                Dirty(uid, active);
                var coordinates = _transform.ToMapCoordinates(active.Coordinates);
                PopupWarning(coordinates,
                    active.WarnRange,
                    "rmc-mortar-shell-impact-warning",
                    "rmc-mortar-shell-impact-warning-above");
            }

            if (time >= active.LandAt)
            {
                _transform.SetCoordinates(uid, active.Coordinates);

                var ev = new MortarShellLandEvent(active.Coordinates);
                RaiseLocalEvent(uid, ref ev);

                if (TryComp(uid, out MortarShellComponent? shell) && shell.ImpactSmoke is { } smoke)
                {
                    Spawn(smoke, active.Coordinates);
                }

                _rmcExplosion.TriggerExplosive(uid);

                if (!EntityManager.IsQueuedForDeletion(uid))
                    QueueDel(uid);
            }
        }
    }

    private void OnMortarLinkLaserDesignatorDoAfter(Entity<MortarComponent> mortar, ref LinkMortarLaserDesignatorDoAfterEvent args)
    {
        if (args.Handled)
            return;

        if (args.Cancelled)
        {
            mortar.Comp.IsLinking = false;
            Dirty(mortar);
            return;
        }

        args.Handled = true;

        var user = args.User;
        var laserDesignator = GetEntity(args.LaserDesignator);

        mortar.Comp.IsLinking = false;
        mortar.Comp.LinkedLaserDesignator = laserDesignator;
        Dirty(mortar);

        var selfMsg = Loc.GetString("rmc-mortar-laser-linked-self", ("mortar", mortar), ("laserDesignator", laserDesignator));
        var othersMsg = Loc.GetString("rmc-mortar-laser-linked-others", ("user", user), ("mortar", mortar), ("laserDesignator", laserDesignator));
        _popup.PopupPredicted(selfMsg, othersMsg, user, user);
    }

    public bool TryToggleLaserTargetingMode(Entity<MortarComponent> mortar, EntityUid user, bool laserMode, bool playSound = true)
    {
        // Xenos cannot toggle mortar targeting mode
        if (HasComp<XenoComponent>(user))
            return false;

        // Mortar must be deployed to toggle targeting mode
        if (!mortar.Comp.Deployed)
        {
            _popup.PopupClient(Loc.GetString("rmc-mortar-not-deployed", ("mortar", mortar)), user, user, PopupType.SmallCaution);
            return false;
        }

        mortar.Comp.LaserTargetingMode = laserMode;

        Dirty(mortar);

        var selfMsg = Loc.GetString(laserMode ? "rmc-mortar-laser-mode-switched-self" : "rmc-mortar-coordinates-mode-switched-self", ("mortar", mortar));
        var othersMsg = Loc.GetString(laserMode ? "rmc-mortar-laser-mode-switched-others" : "rmc-mortar-coordinates-mode-switched-others", ("user", user), ("mortar", mortar));
        _popup.PopupPredicted(selfMsg, othersMsg, user, user);

        if (playSound)
            _audio.PlayPredicted(mortar.Comp.ToggleSound, mortar, user);
        return true;
    }

    public bool TryStartLinkLaserDesignator(Entity<MortarComponent> mortar, EntityUid laserDesignator, EntityUid user)
    {
        if (mortar.Comp.IsLinking)
        {
            _popup.PopupClient(Loc.GetString("rmc-mortar-already-linking"), user, user, PopupType.SmallCaution);
            return false;
        }

        mortar.Comp.IsLinking = true;
        Dirty(mortar);

        var ev = new LinkMortarLaserDesignatorDoAfterEvent(GetNetEntity(laserDesignator));
        var doAfter = new DoAfterArgs(EntityManager, user, mortar.Comp.LaserLinkDelay, ev, mortar)
        {
            BreakOnMove = true,
            NeedHand = true,
            BreakOnHandChange = true,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
        {
            var msg = Loc.GetString("rmc-mortar-linking-start", ("mortar", mortar), ("laserDesignator", laserDesignator));
            _popup.PopupClient(msg, mortar, user);
            return true;
        }
        else
        {
            mortar.Comp.IsLinking = false;
            Dirty(mortar);
            return false;
        }
    }

    public bool TryUpdateLaserTarget(Entity<MortarComponent> mortar, EntityCoordinates coordinates, bool playSound = true, bool laserTargetDelay = true)
    {
        // Only update if coordinates have actually changed
        if (mortar.Comp.LaserTargetCoordinates == coordinates || coordinates == EntityCoordinates.Invalid)
            return false;

        if (!mortar.Comp.LaserTargetingMode || mortar.Comp.LinkedLaserDesignator == null)
            return false;

        if (laserTargetDelay)
        {
            if (mortar.Comp.IsTargeting)
                return false;

            // Create DoAfter for deferred update. This will also show players a clear progress bar.
            // The mortar literally does something before it's ready to fire,
            // so it'll be clear to the player that this isn't a bug but a delay due to some action.
            // Additionally, this makes it easier to check during this delay.
            EnsureComp<DoAfterComponent>(mortar);

            var ev = new MortarLaserTargetUpdateDoAfterEvent(GetNetCoordinates(coordinates));
            var doAfter = new DoAfterArgs(EntityManager, mortar, mortar.Comp.LaserTargetDelay, ev, mortar)
            {
                NeedHand = false,
                BreakOnMove = true, // The mortar must not move.
                BreakOnHandChange = false,
                BreakOnDamage = false,
                RequireCanInteract = false, // Mortar is not a player
                AttemptFrequency = AttemptFrequency.EveryTick,
            };

            if (_doAfter.TryStartDoAfter(doAfter))
            {
                mortar.Comp.IsTargeting = true;
                Dirty(mortar);
                return true;
            }
        }
        else
        {
            // Update immediately
            mortar.Comp.LaserTargetCoordinates = coordinates;
            mortar.Comp.NeedAnnouncement = true;
            Dirty(mortar);

            if (playSound)
            {
                var sound = mortar.Comp.LaserTargetSound;
                if (mortar.Comp.LaserTargetCoordinates != null)
                {
                    bool validCoordinates = ValidateTargetCoordinates(mortar, null, _transform.ToMapCoordinates(mortar.Comp.LaserTargetCoordinates.Value), _transform.GetMapCoordinates(mortar), null, out _);
                    sound = validCoordinates ? mortar.Comp.LaserTargetSound : mortar.Comp.LaserTargetWarningSound;
                }
                _audio.PlayPvs(sound, mortar);
           }
        }
        return true;
    }

    private void OnMortarLaserTargetUpdateAttempt(Entity<MortarComponent> mortar, ref DoAfterAttemptEvent<MortarLaserTargetUpdateDoAfterEvent> args)
    {
        // Cancel if linked designator lost ActiveLaserDesignatorComponent
        var linked = mortar.Comp.LinkedLaserDesignator;
        if (linked == null || !HasComp<ActiveLaserDesignatorComponent>(linked.Value) || mortar.Comp.Deployed == false)
            args.Cancel();
    }

    private void OnGetMortarVerbs(Entity<MortarComponent> mortar, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        var user = args.User;

        // Xenos cannot toggle mortar targeting mode
        if (HasComp<XenoComponent>(user))
            return;

        if (mortar.Comp.Deployed && mortar.Comp.Capacity > 0 &&
            _container.TryGetContainer(mortar, ChamberId, out var chamber) && chamber.ContainedEntities.Count > 0)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Act = () => Unload(mortar, user),
                Text = Loc.GetString("mc-artillery-unload"),
                Priority = -2,
            });
            args.Verbs.Add(new AlternativeVerb
            {
                Priority = -1,
                Act = () => FireSalvo(mortar, user),
                Text = Loc.GetString("mc-artillery-fire", ("count", chamber.ContainedEntities.Count)),
            });
        }

        // Toggle targeting mode verb
        var toggleModeVerb = new AlternativeVerb
        {
            Act = () =>
            {
                var laserMode = !mortar.Comp.LaserTargetingMode;
                TryToggleLaserTargetingMode(mortar, user, laserMode);
            },
            Text = Loc.GetString("rmc-mortar-toggle-mode"),
            Message = Loc.GetString("rmc-mortar-toggle-mode-message"),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/settings.svg.192dpi.png")),
        };

        args.Verbs.Add(toggleModeVerb);
    }

    private void OnMortarLaserTargetUpdateDoAfter(Entity<MortarComponent> mortar, ref MortarLaserTargetUpdateDoAfterEvent args)
    {
        if (args.Cancelled)
        {
            mortar.Comp.IsTargeting = false;
            mortar.Comp.NeedAnnouncement = true;
            Dirty(mortar);

            _audio.PlayPvs(mortar.Comp.LaserTargetWarningSound, mortar);
            return;
        }

        if (args.Handled)
            return;

        args.Handled = true;

        bool validCoordinates = ValidateTargetCoordinates(mortar, null, _transform.ToMapCoordinates(args.TargetCoordinates), _transform.GetMapCoordinates(mortar), null, out _);
        var sound = validCoordinates ? mortar.Comp.LaserTargetSound : mortar.Comp.LaserTargetWarningSound;

        mortar.Comp.LaserTargetCoordinates = GetCoordinates(args.TargetCoordinates);
        mortar.Comp.IsTargeting = false;
        mortar.Comp.NeedAnnouncement = true;
        Dirty(mortar);

        _audio.PlayPvs(sound, mortar);


    }

    private void OnActiveLaserDesignatorShutdown(Entity<ActiveLaserDesignatorComponent> laserDesignator, ref ComponentShutdown args)
    {
        // Clear targets for all mortars linked to this laser designator
        var mortarQuery = EntityQueryEnumerator<MortarComponent>();
        while (mortarQuery.MoveNext(out var mortarUid, out var mortar))
        {
            if (mortar.LinkedLaserDesignator == laserDesignator.Owner)
            {
                mortar.LaserTargetCoordinates = null;
                mortar.NeedAnnouncement = true; // We notify players that the target has been lost.
                Dirty(mortarUid, mortar);

                _audio.PlayPredicted(mortar.LaserTargetWarningSound, mortarUid, null);
            }
        }
    }

    private void OnRangefinderShutdown(Entity<RangefinderComponent> rangefinder, ref ComponentShutdown args)
    {
        // Clear targets for all mortars linked to this laser designator
        var mortarQuery = EntityQueryEnumerator<MortarComponent>();
        while (mortarQuery.MoveNext(out var mortarUid, out var mortar))
        {
            if (mortar.LinkedLaserDesignator == rangefinder.Owner)
            {
                mortar.LinkedLaserDesignator = null;
                mortar.LaserTargetCoordinates = null;
                mortar.NeedAnnouncement = true; // We notify players that the binding has been forcibly reset.
                Dirty(mortarUid, mortar);

                _audio.PlayPredicted(mortar.LaserTargetWarningSound, mortarUid, null);
            }
        }
    }
}
