using Content.Shared._MC._Config;
using Content.Shared._MC.MotionDetector.Components;
using Content.Shared._MC.MotionDetector.Events;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.Shared._MC.MotionDetector;

/// <summary>
/// Plays tactical sensor sounds and applies the listening client's volume setting to detection alerts.
/// </summary>
public sealed partial class MCMotionDetectorAudioSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = null!;
    [Dependency] private IConfigurationManager _config = null!;
    [Dependency] private INetManager _net = null!;

    private float _volumeOffset;

    /// <inheritdoc/>
    public override void Initialize()
    {
        if (_net.IsClient)
            Subs.CVar(_config, MCConfigVars.MotionDetectorVolume, OnGainChanged, true);
    }

    [SubscribeLocalEvent]
    private void OnHostileDetected(
        Entity<MCMotionDetectorAudioComponent> detector,
        ref MCMotionDetectorHostileDetectedEvent args)
    {
        if (_net.IsClient || detector.Comp.DetectionSound is not { } sound ||
            (args.DecoysOnly && !detector.Comp.AlertOnDecoys))
            return;

        if (_audio.PlayPvs(sound, args.Operator) is { } stream)
            EnsureComp<MCMotionDetectorAudioComponent>(stream.Entity);
    }

    [SubscribeLocalEvent]
    private void OnToggled(Entity<MCMotionDetectorAudioComponent> detector, ref MCMotionDetectorToggledEvent args)
    {
        if (_net.IsClient)
            return;

        _audio.PlayPvs(args.Enabled ? detector.Comp.ActivateSound : detector.Comp.DeactivateSound, args.User);
    }

    [SubscribeLocalEvent]
    private void OnAudioStartup(Entity<MCMotionDetectorAudioComponent> stream, ref ComponentStartup args)
    {
        if (_net.IsServer || !TryComp<AudioComponent>(stream, out var audio))
            return;

        var volume = audio.Params.Volume;

        stream.Comp.BaseVolume = volume;
        _audio.SetVolume(stream, volume + _volumeOffset, audio);
    }

    private void OnGainChanged(float gain)
    {
        _volumeOffset = SharedAudioSystem.GainToVolume(float.Clamp(gain, 0f, 1f));

        var query = AllEntityQuery<MCMotionDetectorAudioComponent, AudioComponent>();
        while (query.MoveNext(out var uid, out var stream, out var audio))
        {
            if (stream.BaseVolume is not { } volume)
                continue;

            _audio.SetVolume(uid, volume + _volumeOffset, audio);
        }
    }
}
