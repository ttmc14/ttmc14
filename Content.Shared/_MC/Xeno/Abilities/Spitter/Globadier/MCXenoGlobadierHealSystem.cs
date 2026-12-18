using Content.Shared._MC.Xeno.Heal;
using Content.Shared.Mobs.Components;

namespace Content.Shared._MC.Xeno.Abilities.Spitter.Globadier;

public sealed class MCXenoGlobadierHealSystem : MCXenoAbilitySystem
{
    [Dependency] private readonly EntityLookupSystem _lookup = null!;
    [Dependency] private readonly MCXenoHealSystem _heal = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoGlobadierHealComponent, EntityTerminatingEvent>(OnImpact);
    }

    private void OnImpact(Entity<MCXenoGlobadierHealComponent> glob, ref EntityTerminatingEvent args)
    {
        if (Net.IsClient || Transform(glob).MapUid is null)
            return;

        foreach (var target in _lookup.GetEntitiesInRange<MobStateComponent>(
                     Transform(glob).Coordinates, glob.Comp.Range))
        {
            if (IsLivingHiveMember(glob, target.Owner))
                _heal.Heal(target.Owner, glob.Comp.Healing);
        }
    }
}
