using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Medical;
using Content.Shared.Mobs;
using Content.Shared.Popups;
using Content.Shared.Traits.Assorted;
using Content.Shared._MC.Medical.Defibrillator.Components;
using Content.Shared._RMC14.Medical.Defibrillator;
using Content.Shared._RMC14.TrainingDummy;

namespace Content.Shared._MC.Medical.Defibrillator;

public sealed partial class MCDefibrillatorSystem
{
    private TimeSpan GetDoAfter(Entity<MCDefibrillatorComponent> entity, EntityUid user)
    {
        var skill = _rmcSkills.GetSkill(user, entity.Comp.SkillId);
        if (skill >= entity.Comp.SkillLevel)
            return entity.Comp.DoAfterBase;

        return entity.Comp.DoAfterBase + entity.Comp.DoAfterUnskilledPenalty
            - entity.Comp.DoAfterSkillReduction * skill;
    }

    private float GetHealAmount(Entity<MCDefibrillatorComponent> entity, EntityUid user)
    {
        var skill = _rmcSkills.GetSkill(user, entity.Comp.SkillId);
        return skill <= 0 ? entity.Comp.HealBaseValue : skill * entity.Comp.SkillHealMultiplier;
    }

    private bool TryStart(Entity<MCDefibrillatorComponent> entity, EntityUid target, EntityUid user)
    {
        if (!CanReachPatient(entity, target, user) || !CanUse(entity, target, user))
            return false;

        var args = new DoAfterArgs(EntityManager, user, GetDoAfter(entity, user),
            new MCDefibrillatorApplyDoAfterEvent(), entity, target, entity)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnHandChange = false,
            BreakOnDropItem = !entity.Comp.RequiresWorn,
            DuplicateCondition = DuplicateConditions.SameEvent,
            TargetEffect = "RMCEffectHealBusy",
            MovementThreshold = 0.5f,
            RootEntity = true,
        };

        if (!_doAfter.TryStartDoAfter(args))
            return false;

        if (!args.Event.Handled)
        {
            StartChargingAudio(entity);
            var message = Loc.GetString("mc-defibrillator-begin",
                ("user", Identity.Entity(user, EntityManager)),
                ("target", Identity.Entity(target, EntityManager)));
            _popup.PopupEntity(message, target, PopupType.SmallCaution);
        }

        return true;
    }

    private void TryApply(Entity<MCDefibrillatorComponent> entity, EntityUid target, EntityUid user)
    {
        if (!CanReachPatient(entity, target, user) || !CanUse(entity, target, user))
            return;

        var selfEvent = new SelfBeforeDefibrillatorZapsEvent(user, entity, target);
        RaiseLocalEvent(user, selfEvent);
        if (selfEvent.Cancelled)
            return;

        target = selfEvent.DefibTarget;
        if (!Exists(target))
            return;

        var targetEvent = new TargetBeforeDefibrillatorZapsEvent(user, entity, target);
        RaiseLocalEvent(target, targetEvent);
        if (targetEvent.Cancelled)
            return;

        target = targetEvent.DefibTarget;
        if (!CanReachPatient(entity, target, user) || !CanUse(entity, target, user) ||
            !_mcPowerCellLegacy.TryUseActivatableCharge(entity.Owner, user: user))
            return;

        _useDelay.SetLength(entity.Owner, entity.Comp.UsageDelay, entity.Comp.UsageDelayId);
        _useDelay.TryResetDelay(entity.Owner, id: entity.Comp.UsageDelayId);
        _audio.PlayPvs(entity.Comp.EffectSoundZap, entity);
        _particles.Play(entity.Comp.ZapParticles, _transform.GetMapCoordinates(target));

        var revived = TryReviveTarget(entity, target, user);
        _audio.PlayPvs(revived ? entity.Comp.EffectSoundSuccess : entity.Comp.EffectSoundFailure, entity);

        if (!_mcPowerCellLegacy.HasActivatableCharge(entity.Owner))
            _toggle.TryDeactivate(entity.Owner);
    }

    private bool CanReachPatient(Entity<MCDefibrillatorComponent> entity, EntityUid target, EntityUid user)
    {
        if (!Exists(target))
            return false;

        var equipped = entity.Comp.RequiresWorn
            ? _inventory.TryGetSlotEntity(user, "gloves", out var gloves) && gloves == entity.Owner
            : _hands.IsHolding(user, entity);
        return equipped && _interaction.InRangeUnobstructed(user, target);
    }

    private bool CanUse(Entity<MCDefibrillatorComponent> entity, EntityUid target, EntityUid user)
    {
        if (!_mobState.IsDead(target))
            return false;

        if (!_toggle.IsActivated(entity.Owner))
        {
            _popup.PopupEntity(Loc.GetString("defibrillator-not-on"), entity, user);
            return false;
        }

        return !_useDelay.IsDelayed(entity.Owner, entity.Comp.UsageDelayId) &&
            _mcPowerCellLegacy.HasActivatableCharge(entity.Owner, user: user) &&
            !IsBlocked(entity, target, user);
    }

    private bool IsBlocked(Entity<MCDefibrillatorComponent> entity, EntityUid target, EntityUid user)
    {
        if (HasComp<MCDefibrillatorNoBlockComponent>(entity))
            return false;

        if (TryComp<RMCDefibrillatorBlockedComponent>(target, out var targetBlock))
        {
            _popup.PopupEntity(Loc.GetString(targetBlock.Popup, ("target", target)), entity, user);
            return true;
        }

        var slots = _inventory.GetSlotEnumerator(target, SlotFlags.OUTERCLOTHING);
        while (slots.MoveNext(out var slot))
        {
            if (!TryComp<RMCDefibrillatorBlockedComponent>(slot.ContainedEntity, out var block))
                continue;

            _popup.PopupEntity(Loc.GetString(block.Popup, ("target", target)), entity, user);
            return true;
        }

        return false;
    }

    private bool TryReviveTarget(Entity<MCDefibrillatorComponent> entity, EntityUid target, EntityUid user)
    {
        if (_rotting.IsRotten(target))
        {
            SpeakDiagnostic(entity, "defibrillator-rotten");
            return false;
        }

        if (TryComp<UnrevivableComponent>(target, out var unrevivable))
        {
            SpeakDiagnostic(entity, unrevivable.ReasonMessage);
            return false;
        }

        var heal = entity.Comp.HealTypes * GetHealAmount(entity, user);
        _damageable.TryChangeDamage(target, -heal, true, origin: entity);

        if (!_mobThreshold.TryGetThresholdForState(target, MobState.Dead, out var threshold) ||
            !TryComp<DamageableComponent>(target, out var damageable) || damageable.TotalDamage >= threshold)
        {
            SpeakDiagnostic(entity, "mc-defibrillator-no-response");
            return false;
        }

        _mobState.ChangeMobState(target, MobState.Critical, origin: entity);
        if (_mcRevive.SendReviveRequest(target) || HasComp<RMCTrainingDummyComponent>(target))
        {
            SpeakDiagnostic(entity, "mc-defibrillator-revived");
            return true;
        }

        SpeakDiagnostic(entity, "defibrillator-no-mind");
        return false;
    }

    private void SpeakDiagnostic(EntityUid defibrillator, string message)
    {
        _chat.TrySendInGameICSpeakMessage(defibrillator, Loc.GetString(message), hideLog: true);
    }
}
