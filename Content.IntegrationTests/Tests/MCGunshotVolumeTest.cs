using Content.Shared._MC._Config;
using Content.Shared._MC.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests;

[TestFixture]
public sealed class MCGunshotVolumeTest
{
    [Test]
    public async Task ListenerScalesOnlyGunshotsAndRestoresTheirOriginalVolume()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        var client = pair.Client;
        var server = pair.Server;
        var map = await pair.CreateTestMap(tile: "CMFloorPlating");
        const float baseVolume = -6f;
        var sound = new SoundPathSpecifier("/Audio/Weapons/Guns/Gunshots/smg.ogg",
            AudioParams.Default.WithVolume(baseVolume).WithLoop(true));
        NetEntity shot = default;
        NetEntity other = default;

        await client.WaitPost(() => client.CfgMan.SetCVar(MCConfigVars.GunshotVolume, 0f));
        await server.WaitPost(() =>
        {
            var audio = server.System<SharedAudioSystem>();
            var listener = server.PlayerMan.GetSessionById(client.Session!.UserId);
            var stream = audio.PlayEntity(sound, listener, map.Grid)!.Value;
            server.System<MCGunshotAudioSystem>().MarkGunshot(stream);
            shot = server.EntMan.GetNetEntity(stream.Entity);
            other = server.EntMan.GetNetEntity(audio.PlayEntity(sound, listener, map.Grid)!.Value.Entity);
        });
        await pair.RunTicksSync(10);

        await client.WaitAssertion(() =>
        {
            var gunshot = client.EntMan.GetComponent<AudioComponent>(client.EntMan.GetEntity(shot));
            var unaffected = client.EntMan.GetComponent<AudioComponent>(client.EntMan.GetEntity(other));
            Assert.That(gunshot.Params.Volume, Is.EqualTo(float.NegativeInfinity));
            client.CfgMan.SetCVar(MCConfigVars.GunshotVolume, 0.5f);
            Assert.That(gunshot.Params.Volume, Is.EqualTo(baseVolume + SharedAudioSystem.GainToVolume(0.5f)));
            Assert.That(unaffected.Params.Volume, Is.EqualTo(baseVolume));
            client.CfgMan.SetCVar(MCConfigVars.GunshotVolume, 1f);
            Assert.That(gunshot.Params.Volume, Is.EqualTo(baseVolume));
        });

        await pair.CleanReturnAsync();
    }
}
