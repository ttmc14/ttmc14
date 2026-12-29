using System.Linq;
using Content.Client._MC.Settings;
using Content.Client._MC.Settings.Tabs;
using Content.Client.Options.UI;
using Content.Shared._MC._Config;
using Content.Shared._RMC14.CCVar;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.Log;
using Robust.Shared.Map;

namespace Content.IntegrationTests._MC.Settings;

[TestFixture]
public sealed class MCParticleOptionsTest
{
    /// <summary>
    /// Checks that the acid spray preview option reloads the shared preview preference.
    /// </summary>
    [Test]
    public async Task AcidSprayPreviewFollowsSavedPreference()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        var client = pair.Client;
        await client.WaitAssertion(() =>
        {
            var config = client.ResolveDependency<IConfigurationManager>();
            var previous = config.GetCVar(RMCCVars.RMCXenoAbilityPreviews);
            using var window = new MCSettingsMenu();
            var tab = window.FindControl<MCUITab>("MCUI");
            var preview = tab.FindControl<CheckBox>("AcidSprayPreview");
            try
            {
                Assert.That(preview.Pressed, Is.EqualTo(previous));
                config.SetCVar(RMCCVars.RMCXenoAbilityPreviews, !previous);
                window.UpdateTabs();
                Assert.That(preview.Pressed, Is.EqualTo(!previous));
            }
            finally
            {
                config.SetCVar(RMCCVars.RMCXenoAbilityPreviews, previous);
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task CustomParticleSettingsSurvivePresetChangesAndRespectApplyAndReset()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Map = "MCTalos",
            NoLoadTestPrototypes = true,
        });
        var client = pair.Client;
        var config = client.ResolveDependency<IConfigurationManager>();
        MCSettingsMenu window = null!;
        MCGraphicsTab tab = null!;
        OptionButton quality = null!;
        Slider density = null!;
        Slider limit = null!;
        Slider share = null!;

        await client.WaitAssertion(() =>
        {
            window = new MCSettingsMenu();
            window.OpenCentered();
            tab = window.FindControl<MCGraphicsTab>("MCGraphics");
            var tabs = window.FindControl<TabContainer>("Tabs");
            tabs.CurrentTab = tab.GetPositionInParent();
            quality = tab.FindControl<OptionDropDown>("ParticleQuality").Button;
            density = tab.FindControl<OptionSlider>("ParticleDensity").Slider;
            limit = tab.FindControl<OptionSlider>("ParticleLimit").Slider;
            share = tab.FindControl<OptionSlider>("ParticleEmitterShare").Slider;

            Assert.That(quality.SelectedId, Is.EqualTo(3));
            density.Value = 65;
            limit.Value = 1536;
            share.Value = 25;
            Assert.That(quality.SelectedId, Is.EqualTo(4));
            Assert.That(config.GetCVar(MCConfigVars.ParticleQuality), Is.EqualTo(3));
        });

        async Task Click(Control control)
        {
            var center = new ScreenCoordinates(control.GlobalPixelPosition + control.PixelSize / 2, control.Window!.Id);
            foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
            {
                var args = new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick, state, center,
                    default, default, default);
                await client.DoGuiEvent(control, args);
            }
        }

        async Task SelectQuality(int id)
        {
            await Click(quality);
            var popup = quality.OptionsScroll.Children.OfType<BoxContainer>().Single();
            var options = popup.Children.OfType<BoxContainer>().Single();
            await Click(options.GetChild(quality.GetIdx(id)));
        }

        async Task Apply()
        {
            // The test client has no config file. SaveToFile warns after applying the CVars in memory.
            var log = client.ResolveDependency<ILogManager>().GetSawmill("cfg");
            var previous = log.Level;
            try
            {
                log.Level = LogLevel.Error;
                await Click(tab.Control.FindControl<Button>("ApplyButton"));
            }
            finally
            {
                log.Level = previous;
            }
        }

        await Apply();
        await client.WaitAssertion(() =>
        {
            Assert.That(config.GetCVar(MCConfigVars.ParticleQuality), Is.EqualTo(4));
            Assert.That(config.GetCVar(MCConfigVars.ParticleDensity), Is.EqualTo(65));
            Assert.That(config.GetCVar(MCConfigVars.ParticleLimit), Is.EqualTo(1536));
            Assert.That(config.GetCVar(MCConfigVars.ParticleEmitterShare), Is.EqualTo(25));
        });

        await SelectQuality(1);
        await client.WaitAssertion(() =>
        {
            Assert.That(density.Value, Is.EqualTo(25));
            Assert.That(limit.Value, Is.EqualTo(768));
            Assert.That(share.Value, Is.EqualTo(50));
        });
        await Apply();
        await client.WaitPost(window.UpdateTabs);
        await SelectQuality(4);
        await client.WaitAssertion(() =>
        {
            Assert.That(density.Value, Is.EqualTo(65));
            Assert.That(limit.Value, Is.EqualTo(1536));
            Assert.That(share.Value, Is.EqualTo(25));
        });

        await Click(tab.Control.FindControl<Button>("ResetButton"));
        await client.WaitAssertion(() => Assert.That(quality.SelectedId, Is.EqualTo(1)));
        await Click(tab.Control.FindControl<Button>("DefaultButton"));
        await client.WaitAssertion(() =>
        {
            Assert.That(quality.SelectedId, Is.EqualTo(3));
            Assert.That(limit.Value, Is.EqualTo(4096));
            Assert.That(config.GetCVar(MCConfigVars.ParticleQuality), Is.EqualTo(1));
        });
        await Apply();
        await client.WaitPost(window.Close);
        await pair.CleanReturnAsync();
    }
}
