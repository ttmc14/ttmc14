using Content.Shared._MC._Config;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.Shared._MC.Audio;

public sealed class MCGunshotAudioSystem : EntitySystem
{
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly IConfigurationManager _config = default!;
    [Dependency] private readonly INetManager _net = default!;

    private float _volumeOffset;

    /// <inheritdoc/>
    public override void Initialize()
    {
        SubscribeLocalEvent<MCGunshotAudioComponent, ComponentStartup>(OnStartup);

        if (_net.IsClient)
        {
            Subs.CVar(_config, MCConfigVars.GunshotVolume, OnGainChanged, true);
        }
    }

    /// <summary>
    /// Plays a predicted gunshot at the weapon using each listener's volume setting.
    /// </summary>
    public void PlayPredicted(SoundSpecifier? sound, EntityUid weapon, EntityUid? user)
        => MarkGunshot(_audio.PlayPredicted(sound, weapon, user));

    /// <summary>
    /// Applies the listener's gunshot volume setting to a playing audio stream.
    /// </summary>
    public void MarkGunshot((EntityUid Entity, AudioComponent Component)? stream)
    {
        if (stream is { } audio)
        {
            EnsureComp<MCGunshotAudioComponent>(audio.Entity);
        }
    }

    private void OnStartup(Entity<MCGunshotAudioComponent> ent, ref ComponentStartup args)
    {
        if (_net.IsServer || !TryComp<AudioComponent>(ent, out var audio))
            return;

        ent.Comp.BaseVolume = audio.Params.Volume;
        _audio.SetVolume(ent, ent.Comp.BaseVolume + _volumeOffset, audio);
    }

    private void OnGainChanged(float gain)
    {
        _volumeOffset = SharedAudioSystem.GainToVolume(Math.Clamp(gain, 0f, 1f));
        var query = AllEntityQuery<MCGunshotAudioComponent, AudioComponent>();
        while (query.MoveNext(out var uid, out var gunshot, out var audio))
        {
            _audio.SetVolume(uid, gunshot.BaseVolume + _volumeOffset, audio);
        }
    }
}
