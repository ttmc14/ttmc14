using Content.Shared.Atmos.Rotting;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Timing;
using Content.Shared._MC.Chat;
using Content.Shared._MC.Electrical.PowerCell.Legacy;
using Content.Shared._MC.Medical.Revive;
using Content.Shared._MC.Particles;
using Content.Shared._RMC14.Marines.Skills;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Shared._MC.Medical.Defibrillator;

public sealed partial class MCDefibrillatorSystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly SharedAudioSystem _audio = null!;
    [Dependency] private readonly DamageableSystem _damageable = null!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = null!;
    [Dependency] private readonly SharedHandsSystem _hands = null!;
    [Dependency] private readonly SharedInteractionSystem _interaction = null!;
    [Dependency] private readonly InventorySystem _inventory = null!;
    [Dependency] private readonly ItemToggleSystem _toggle = null!;
    [Dependency] private readonly MobStateSystem _mobState = null!;
    [Dependency] private readonly MobThresholdSystem _mobThreshold = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;
    [Dependency] private readonly UseDelaySystem _useDelay = null!;
    [Dependency] private readonly SharedRottingSystem _rotting = null!;

    // RMC
    [Dependency] private readonly SkillsSystem _rmcSkills = null!;

    // MC
    [Dependency] private readonly MCReviveSharedSystem _mcRevive = null!;
    [Dependency] private readonly MCSharedChatSystem _chat = null!;
    [Dependency] private readonly MCSharedParticleSystem _particles = null!;
    [Dependency] private readonly SharedTransformSystem _transform = null!;
    [Dependency] private readonly MCPowerCellProviderSharedSystem _mcPowerCellLegacy = null!;
}
