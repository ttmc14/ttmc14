using Content.Shared._MC.Vehicle.Ridden.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Whitelist;

namespace Content.Shared._MC.Vehicle.Ridden;

public sealed partial class MCVehicleRiddenSystem
{
    [Dependency] private readonly EntityWhitelistSystem _entityWhitelist = null!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutionContainer = null!;

    private void OnInteractUsing(Entity<MCVehicleRiddenComponent> entity, ref InteractUsingEvent args)
    {
        if (_net.IsClient || args.Handled ||
            !_entityWhitelist.IsWhitelistPassOrNull(entity.Comp.RefillWhitelist, args.Used) ||
            !_solutionContainer.TryGetDrainableSolution(args.Used, out var solution, out var contents))
            return;

        args.Handled = true;
        if (entity.Comp.Fuel >= entity.Comp.FuelMax)
        {
            _popup.PopupEntity(Loc.GetString("mc-vehicle-fuel-full"), entity, args.User, PopupType.SmallCaution);
            return;
        }

        var remainingPour = FixedPoint2.New(entity.Comp.ReagentPerPour);
        var fuelAdded = 0f;
        foreach (var (reagent, multiplier) in entity.Comp.AllowedReagents)
        {
            if (remainingPour <= FixedPoint2.Zero)
                break;

            var pour = FixedPoint2.Min(contents.GetTotalPrototypeQuantity(reagent.Id), remainingPour);
            var fuelYield = entity.Comp.FuelPerPour * (pour.Float() / entity.Comp.ReagentPerPour) * multiplier;
            if (fuelYield <= 0f || pour <= FixedPoint2.Zero ||
                !_solutionContainer.RemoveReagent(solution.Value, reagent.Id, pour))
                continue;

            remainingPour -= pour;
            fuelAdded += fuelYield;
        }

        if (fuelAdded <= 0f)
        {
            _popup.PopupEntity(Loc.GetString("mc-vehicle-fuel-can-empty"), entity, args.User, PopupType.SmallCaution);
            return;
        }

        var wasEmpty = entity.Comp.Fuel <= 0f;
        entity.Comp.Fuel = float.Min(entity.Comp.Fuel + fuelAdded, entity.Comp.FuelMax);
        DirtyField(entity, entity.Comp, nameof(MCVehicleRiddenComponent.Fuel));
        _audio.PlayPvs(entity.Comp.EffectSoundRefill, entity);

        if (wasEmpty)
        {
            _actionBlocker.UpdateCanMove(entity);
            if (entity.Comp.Operated)
                StartEngineSound(entity);
        }

        var percent = entity.Comp.Fuel / entity.Comp.FuelMax;
        _popup.PopupEntity(Loc.GetString("mc-vehicle-fuel-refilled", ("fuel", percent.ToString("P0"))), entity, args.User);
    }
}
