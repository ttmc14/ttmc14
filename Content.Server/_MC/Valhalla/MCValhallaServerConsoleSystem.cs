using Content.Server._MC.Xeno.Hive;
using Content.Server.GameTicking;
using Content.Server.Maps;
using Content.Server.Mind;
using Content.Server.Preferences.Managers;
using Content.Server.Station.Systems;
using Content.Shared._MC.Valhalla;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._MC.Valhalla;

/// <summary>
/// Spawns training characters and transfers control to the selected character in Valhalla.
/// </summary>
public sealed partial class MCValhallaServerConsoleSystem : MCValhallaConsoleSystem
{
    private static readonly ProtoId<GameMapPrototype> ValhallaMap = "MCValhalla";
    private static readonly ProtoId<JobPrototype> DefaultRole = "MCSquadMarine";
    private static readonly EntProtoId Visor = "MCGlassesHudXeno";
    private const string EyesSlot = "eyes";

    [Dependency] private IGameMapManager _gameMaps = null!;
    [Dependency] private IServerPreferencesManager _preferences = null!;
    [Dependency] private GameTicker _ticker = null!;
    [Dependency] private InventorySystem _inventory = null!;
    [Dependency] private MCXenoHiveSystem _hive = null!;
    [Dependency] private MindSystem _mind = null!;
    [Dependency] private SharedRoleSystem _roles = null!;
    [Dependency] private StationSpawningSystem _stationSpawning = null!;
    [Dependency] private UserInterfaceSystem _ui = null!;
    [Dependency] private XenoSystem _xeno = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<PlayerBeforeSpawnEvent>(OnBeforeSpawn);
        SubscribeLocalEvent<MCValhallaConsoleComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);
        Subs.BuiEvents<MCValhallaConsoleComponent>(MCValhallaConsoleUi.Key, sub =>
        {
            sub.Event<BoundUIOpenedEvent>(OnOpened);
            sub.Event<MCValhallaSpawnMarineMessage>(OnSpawnMarine);
            sub.Event<MCValhallaSpawnXenoMessage>(OnSpawnXeno);
        });
    }

    private void OnBeforeSpawn(PlayerBeforeSpawnEvent args)
    {
        if (args.Handled || !IsValhallaMap())
            return;

        var consoles = EntityQueryEnumerator<MCValhallaConsoleComponent, TransformComponent>();
        while (consoles.MoveNext(out var uid, out var console, out var transform))
        {
            if (transform.MapID != _ticker.DefaultMap)
                continue;

            var coordinates = transform.Coordinates.Offset(console.PlayerOffset);
            var marine = SpawnMarine(coordinates, DefaultRole, args.Profile);
            TakeControl(args.Player, marine, DefaultRole);
            args.Handled = true;
            return;
        }
    }

    private void OnOpenAttempt(Entity<MCValhallaConsoleComponent> console, ref ActivatableUIOpenAttemptEvent args)
    {
        if (!IsTrainingConsole(console))
            args.Cancel();
    }

    private void OnOpened(Entity<MCValhallaConsoleComponent> console, ref BoundUIOpenedEvent args)
    {
        _ui.SetUiState(console.Owner, MCValhallaConsoleUi.Key,
            new MCValhallaConsoleState(console.Comp.Marines, console.Comp.Xenos));
    }

    private void OnSpawnMarine(Entity<MCValhallaConsoleComponent> console, ref MCValhallaSpawnMarineMessage args)
    {
        if (!IsTrainingConsole(console) || !console.Comp.Marines.Contains(args.Role) ||
            !TryComp<ActorComponent>(args.Actor, out var actor))
            return;

        var preferences = _preferences.GetPreferences(actor.PlayerSession.UserId);
        var profile = preferences.SelectedCharacter as HumanoidCharacterProfile;
        var coordinates = GetSpawnCoordinates(console, args.Control);
        var marine = SpawnMarine(coordinates, args.Role, args.Control ? profile : null);
        if (args.Control)
            TakeControl(actor.PlayerSession, marine, args.Role);
    }

    private void OnSpawnXeno(Entity<MCValhallaConsoleComponent> console, ref MCValhallaSpawnXenoMessage args)
    {
        if (!IsTrainingConsole(console) || !console.Comp.Xenos.Contains(args.Caste) ||
            !TryComp<ActorComponent>(args.Actor, out var actor) || _hive.DefaultHive is not { } hive)
            return;

        var xeno = SpawnAtPosition(args.Caste, GetSpawnCoordinates(console, args.Control));
        _xeno.MakeXeno(xeno);
        _hive.SetHive(xeno, hive);
        if (args.Control)
            TakeControl(actor.PlayerSession, xeno);
    }

    private bool IsTrainingConsole(EntityUid console)
    {
        return IsValhallaMap() && Transform(console).MapID == _ticker.DefaultMap;
    }

    private bool IsValhallaMap()
    {
        return _gameMaps.GetSelectedMap()?.ID == ValhallaMap.Id;
    }

    private EntityCoordinates GetSpawnCoordinates(Entity<MCValhallaConsoleComponent> console, bool control)
    {
        var offset = control ? console.Comp.PlayerOffset : console.Comp.TargetOffset;
        return Transform(console).Coordinates.Offset(offset);
    }

    private EntityUid SpawnMarine(
        EntityCoordinates coordinates,
        ProtoId<JobPrototype> role,
        HumanoidCharacterProfile? profile)
    {
        var marine = _stationSpawning.SpawnPlayerMob(coordinates, role, profile, station: null);
        if (!_inventory.SpawnItemInSlot(marine, EyesSlot, Visor.Id, silent: true, force: true))
            SpawnAtPosition(Visor, coordinates);

        return marine;
    }

    private void TakeControl(ICommonSession player, EntityUid character, ProtoId<JobPrototype>? role = null)
    {
        var mind = _mind.CreateMind(player.UserId, MetaData(character).EntityName);
        _mind.TransferTo(mind, character);
        if (role is { } job)
            _roles.MindAddJobRole(mind, silent: true, jobPrototype: job);
    }
}
