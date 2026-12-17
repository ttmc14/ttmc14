using System.Linq;
using Content.Shared._MC.Armor.Modules.Features.Vali.Components;
using Content.Shared._MC.Armor.Modules.Features.Vali.Events;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Armor.Modules.Features.Vali;

public sealed class MCValiIndicatorSystem : EntitySystem
{
    [Dependency] private readonly INetManager _net = null!;
    [Dependency] private readonly IGameTiming _timing = null!;

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCValiWearerComponent, MCValiNecrosisVisualChangedEvent>(OnNecrosisChanged);
    }

    internal void SetModuleFill(EntityUid wearer, EntityUid module, float? fill)
    {
        if (TerminatingOrDeleted(wearer))
            return;

        if (fill is { } value)
        {
            var indicator = EnsureComp<MCValiWearerComponent>(wearer);
            indicator.ModuleFills[module] = value;
            UpdateFill((wearer, indicator));
        }
        else if (TryComp<MCValiWearerComponent>(wearer, out var indicator))
        {
            indicator.ModuleFills.Remove(module);
            if (indicator.ModuleFills.Count == 0)
            {
                RemComp<MCValiWearerComponent>(wearer);
                return;
            }

            UpdateFill((wearer, indicator));
        }
    }

    private void UpdateFill(Entity<MCValiWearerComponent> entity)
    {
        var fill = entity.Comp.ModuleFills.Values.Max();
        if (entity.Comp.Fill == fill)
            return;

        entity.Comp.Fill = fill;
        Dirty(entity);
    }

    private void OnNecrosisChanged(Entity<MCValiWearerComponent> entity, ref MCValiNecrosisVisualChangedEvent args)
    {
        if (_net.IsClient || TerminatingOrDeleted(entity))
            return;

        if (args.Active)
        {
            var effect = EnsureComp<MCValiNecrosisEffectComponent>(entity);
            if (effect.Modules.Add(args.Module) && effect.Modules.Count == 1)
            {
                effect.StartedAt = _timing.CurTime;
                Dirty(entity.Owner, effect);
            }

            return;
        }

        if (TryComp<MCValiNecrosisEffectComponent>(entity, out var active) &&
            active.Modules.Remove(args.Module) && active.Modules.Count == 0)
        {
            RemComp<MCValiNecrosisEffectComponent>(entity);
        }
    }
}
