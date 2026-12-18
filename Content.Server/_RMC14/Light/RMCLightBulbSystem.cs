using Content.Server.Light.Components;
using Content.Server.Light.EntitySystems;
using Content.Shared.Light;
using Content.Shared.Light.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Server.Audio;

namespace Content.Server._RMC14.Light;

public sealed class RMCLightBulbSystem : EntitySystem
{
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly LightBulbSystem _lightBulb = default!;
    [Dependency] private readonly PoweredLightSystem _poweredLight = default!;
    [Dependency] private readonly SharedPointLightSystem _pointLight = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<RMCBreakLightOnAttackComponent, AttackedEvent>(OnBreakLightAttacked);
    }

    /// <summary>
    /// Checks whether a marked light still has an intact bulb or a working built-in light.
    /// </summary>
    public bool CanBreakOnAttack(EntityUid uid)
    {
        if (!HasComp<RMCBreakLightOnAttackComponent>(uid))
            return false;

        if (TryComp<PoweredLightComponent>(uid, out var fixture))
        {
            return _poweredLight.GetBulb(uid, fixture) is { } bulb &&
                   TryComp<LightBulbComponent>(bulb, out var inserted) && inserted.State != LightBulbState.Broken;
        }

        if (TryComp<LightBulbComponent>(uid, out var bareBulb))
            return bareBulb.State != LightBulbState.Broken;

        return _pointLight.TryGetLight(uid, out var light) && light.Enabled;
    }

    private void OnBreakLightAttacked(Entity<RMCBreakLightOnAttackComponent> ent, ref AttackedEvent args)
    {
        if (!CanBreakOnAttack(ent))
            return;

        if (TryComp<PoweredLightComponent>(ent, out var fixture))
        {
            _poweredLight.TryDestroyBulb(ent, fixture);
            return;
        }

        Color color;
        if (TryComp<LightBulbComponent>(ent, out var lightBulb))
        {
            color = lightBulb.Color;
            _lightBulb.SetState(ent, LightBulbState.Broken, lightBulb);
        }
        else
        {
            color = _pointLight.TryGetLight(ent, out var light) ? light.Color : Color.White;
            _pointLight.SetEnabled(ent, false);
            var appearance = EnsureComp<AppearanceComponent>(ent);
            _appearance.SetData(ent, PoweredLightVisuals.BulbState, PoweredLightState.Broken, appearance);
        }

        _audio.PlayPvs(ent.Comp.Sound, ent);
        var broken = new FixtureLightBrokenEvent(color);
        RaiseLocalEvent(ent, ref broken);
    }
}
