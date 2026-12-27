using Content.Shared._MC.MotionDetector.Components;
using Content.Shared._MC.MotionDetector.Events;
using Content.Shared._RMC14.Attachable.Events;
using Content.Shared._RMC14.Attachable.Systems;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._MC.MotionDetector;

public sealed partial class MCMotionDetectorClientSystem : EntitySystem
{
    private static readonly TimeSpan ScanLifetime = TimeSpan.FromSeconds(1);

    [Dependency] private AttachableHolderSystem _attachments = null!;
    [Dependency] private IOverlayManager _overlays = null!;
    [Dependency] private IPlayerManager _player = null!;
    [Dependency] private SpriteSystem _sprites = null!;
    [Dependency] private IGameTiming _timing = null!;

    private readonly Dictionary<NetEntity, (MCMotionDetectorBlip[] Blips, TimeSpan Received)> _scans = [];
    private readonly List<NetEntity> _expired = [];

    public override void Initialize() =>
        _overlays.AddOverlay(new MCMotionDetectorOverlay(EntityManager, _sprites, _scans, _timing));

    public override void Shutdown() =>
        _overlays.RemoveOverlay<MCMotionDetectorOverlay>();

    public override void Update(float frameTime)
    {
        _expired.Clear();

        foreach (var (detector, scan) in _scans)
        {
            if (_timing.CurTime - scan.Received >= ScanLifetime)
                _expired.Add(detector);
        }

        foreach (var detector in _expired)
            _scans.Remove(detector);
    }

    [SubscribeNetworkEvent]
    private void OnScan(MCMotionDetectorScanEvent args)
    {
        if (_player.LocalEntity is not { } player || GetNetEntity(player) != args.User)
            return;

        if (args.Blips.Length == 0)
        {
            _scans.Remove(args.Detector);
            return;
        }

        _scans[args.Detector] = (args.Blips, _timing.CurTime);
    }

    [SubscribeLocalEvent]
    private void OnPlayerDetached(LocalPlayerDetachedEvent args) =>
        _scans.Clear();

    [SubscribeLocalEvent]
    private void OnDetectorAppearance(Entity<MCMotionDetectorComponent> detector, ref AppearanceChangeEvent args)
    {
        var sprite = (detector.Owner, args.Sprite);
        if (!_sprites.LayerMapTryGet(sprite, "sensor", out var layer, logMissing: false))
            return;

        var scanning = args.TryGetData<bool>(MCMotionDetectorVisuals.Scanning, out var enabled) && enabled is true;
        _sprites.LayerSetRsiState(sprite, layer, scanning ? "minidetector_on" : "minidetector");

        if (!_attachments.TryGetHolder(detector, out var holder) ||
            !_attachments.TryGetSlotId(holder.Value, detector, out var slot))
            return;

        var refresh = new AttachableHolderAttachablesAlteredEvent(detector, slot, AttachableAlteredType.AppearanceChanged);
        RaiseLocalEvent(holder.Value, ref refresh);
    }
}
