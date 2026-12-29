using Robust.Shared;
using Robust.Shared.Configuration;

namespace Content.Shared._MC._Config;

[CVarDefs]
public sealed partial class MCConfigVars : CVars
{
    public static readonly CVarDef<bool> QoLRunAlert =
        CVarDef.Create("mc.qol.run_alert", true, CVar.ARCHIVE | CVar.CLIENT);

    public static readonly CVarDef<bool> ChatEmoji =
        CVarDef.Create("mc.chat.emoji", true, CVar.ARCHIVE | CVar.CLIENT);

    /// <summary>
    /// Gain applied to gunshots on the listening client.
    /// </summary>
    public static readonly CVarDef<float> GunshotVolume =
        CVarDef.Create("mc.audio.gunshot_volume", 1f, CVar.ARCHIVE | CVar.CLIENT);

    /// <summary>
    /// Gain applied to tactical sensor detection alerts on the listening client.
    /// </summary>
    public static readonly CVarDef<float> MotionDetectorVolume =
        CVarDef.Create("mc.audio.motion_detector_volume", 1f, CVar.ARCHIVE | CVar.CLIENT);

    /// <summary>
    /// Selects the client particle preset. Values 0 through 3 retain the original presets and 4 uses custom values.
    /// </summary>
    public static readonly CVarDef<int> ParticleQuality =
        CVarDef.Create("mc.graphics.particle_quality", 3, CVar.ARCHIVE | CVar.CLIENTONLY);

    /// <summary>
    /// Scales particle burst counts and stream rates as a percentage of full quality.
    /// </summary>
    public static readonly CVarDef<int> ParticleDensity =
        CVarDef.Create("mc.graphics.particle_density", 100, CVar.ARCHIVE | CVar.CLIENTONLY);

    /// <summary>
    /// Limits the total number of live particles in the custom preset.
    /// </summary>
    public static readonly CVarDef<int> ParticleLimit =
        CVarDef.Create("mc.graphics.particle_limit", 4096, CVar.ARCHIVE | CVar.CLIENTONLY);

    /// <summary>
    /// Maximum percentage of the custom particle limit available to attached emitters.
    /// </summary>
    public static readonly CVarDef<int> ParticleEmitterShare =
        CVarDef.Create("mc.graphics.particle_emitter_share", 50, CVar.ARCHIVE | CVar.CLIENTONLY);

    /**
     * UI
     */

    public static readonly CVarDef<bool> UISlotControlClipping =
        CVarDef.Create("mc.ui.slot_control_clipping", true, CVar.ARCHIVE | CVar.CLIENT);

    public static readonly CVarDef<bool> UIRadialSpawnAtMouse =
        CVarDef.Create("mc.ui.radial_mouse_coords", true, CVar.ARCHIVE | CVar.CLIENT);

    /// <summary>
    /// Shows configured markers over walls on the local client.
    /// </summary>
    public static readonly CVarDef<bool> ShowWallMarkers =
        CVarDef.Create("mc.ui.show_wall_markers", false, CVar.REPLICATED | CVar.SERVER);

    /**
     * Z-Levels
     */

    public static readonly CVarDef<float> ZLevelsOffset =
        CVarDef.Create("mc.z_levels.offset", 0f, CVar.ARCHIVE | CVar.CLIENT);

    public static readonly CVarDef<int> ZLevelsPhysicsTickRate =
        CVarDef.Create("mc.z_levels.physics.tick_rate", 60, CVar.ARCHIVE);

    public static readonly CVarDef<bool> ZLevelsPhysicsClientSimulation =
        CVarDef.Create("mc.z_levels.physics.client_simulation", true, CVar.ARCHIVE | CVar.CLIENT);

    /**
     * Vote
     */

    public static readonly CVarDef<bool> VoteEnabled =
        CVarDef.Create("mc.vote.enabled", true, CVar.SERVER | CVar.SERVERONLY);

    public static readonly CVarDef<int> VoteExcludeLast =
        CVarDef.Create("mc.vote.exclude_last", 2, CVar.SERVER | CVar.SERVERONLY);

    public static readonly CVarDef<bool> VoteCarryover =
        CVarDef.Create("mc.vote.carryover", true, CVar.SERVER | CVar.SERVERONLY);

    /**
     * Round
     */

    public static readonly CVarDef<int> RoundForceEndHijackTimeMinutes =
        CVarDef.Create("mc.round.hijack_end_time_minutes", 25, CVar.REPLICATED | CVar.SERVER);

    public static readonly CVarDef<bool> RoundCanEnd =
        CVarDef.Create("mc.round.can_end", true, CVar.REPLICATED | CVar.SERVER);

    /**
     * ASRS
     */

    /// <summary>
    /// Allows ASRS deliveries to active supply beacons on any map.
    /// </summary>
    public static readonly CVarDef<bool> AsrsAllowDeliveryAnywhere =
        CVarDef.Create("mc.asrs.allow_delivery_anywhere", false, CVar.SERVERONLY);

    /**
     * Fire
     */

    public static readonly CVarDef<bool> FireResistOnDeath =
        CVarDef.Create("mc.fire_resist_on_death", true, CVar.SERVER | CVar.REPLICATED);
}
