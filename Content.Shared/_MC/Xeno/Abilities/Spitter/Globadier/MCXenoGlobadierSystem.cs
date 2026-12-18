using Content.Shared._MC.Xeno.Abilities.Defiler.ReagentSelector.Events;
using Content.Shared._MC.Xeno.Construction;
using Content.Shared._MC.Xeno.Spit;
using Content.Shared.Popups;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Xeno.Abilities.Spitter.Globadier;

public sealed class MCXenoGlobadierSystem : MCXenoAbilitySystem
{
    private static readonly TimeSpan Refill = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan AcidMineRefill = TimeSpan.FromSeconds(40);
    private static readonly TimeSpan GasMineRefill = TimeSpan.FromSeconds(80);
    private const int MaxAcidMines = 6;
    private const int MaxGasMines = 3;

    [Dependency] private readonly IGameTiming _timing = null!;
    [Dependency] private readonly MCSharedXenoSpitSystem _spit = null!;
    [Dependency] private readonly MCXenoConstructionSystem _construction = null!;
    [Dependency] private readonly SharedPopupSystem _popup = null!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MCXenoGlobadierComponent, MCXenoReagentSelectorSetEvent>(OnSelect);
        SubscribeLocalEvent<MCXenoGlobadierComponent, MCXenoGlobadierThrowActionEvent>(OnThrow);
        SubscribeLocalEvent<MCXenoGlobadierComponent, MCXenoGlobadierPlaceMineActionEvent>(OnPlaceMine);
    }

    private void OnSelect(Entity<MCXenoGlobadierComponent> spitter, ref MCXenoReagentSelectorSetEvent args)
    {
        if (Net.IsClient || !spitter.Comp.Projectiles.TryGetValue(args.Key, out var projectile))
            return;

        spitter.Comp.Selected = projectile;
        Dirty(spitter);
    }

    private void OnThrow(Entity<MCXenoGlobadierComponent> spitter, ref MCXenoGlobadierThrowActionEvent args)
    {
        if (args.Handled || !_spit.TryGetShotCoordinates(spitter, args.Target, out var origin, out var target))
            return;

        if (spitter.Comp.Stock == 0)
        {
            _popup.PopupClient(Loc.GetString("mc-xeno-globadier-empty"), spitter, spitter);
            return;
        }

        if (!TryUseAction(spitter, args.Action))
            return;

        args.Handled = true;

        if (Net.IsClient)
            return;

        if (spitter.Comp.Stock == spitter.Comp.Capacity)
            spitter.Comp.NextRefill = _timing.CurTime + Refill;

        spitter.Comp.Stock--;
        Dirty(spitter);
        _spit.Shoot(spitter, origin, target, spitter.Comp.Selected, 1, Angle.Zero,
            8f, fixedDistance: 7);
    }

    private void OnPlaceMine(Entity<MCXenoGlobadierComponent> spitter, ref MCXenoGlobadierPlaceMineActionEvent args)
    {
        var coordinates = Transform(spitter).Coordinates;
        if (args.Handled || !_construction.CanPlace(spitter, coordinates, out _, needsWeeds: true))
            return;

        ref var stock = ref (args.Gas ? ref spitter.Comp.GasMines : ref spitter.Comp.AcidMines);
        if (stock == 0)
        {
            _popup.PopupClient(Loc.GetString("mc-xeno-globadier-mines-empty"), spitter, spitter);
            return;
        }

        if (!TryUseAction(spitter, args.Action))
            return;

        args.Handled = true;

        if (Net.IsClient)
            return;

        if (args.Gas && stock == MaxGasMines)
            spitter.Comp.NextGasMine = _timing.CurTime + GasMineRefill;

        if (!args.Gas && stock == MaxAcidMines)
            spitter.Comp.NextAcidMine = _timing.CurTime + AcidMineRefill;

        stock--;
        Dirty(spitter);

        var mine = Spawn(args.Mine, coordinates);
        MCXenoHive.SetSameHive(spitter.Owner, mine);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (Net.IsClient)
            return;

        var query = EntityQueryEnumerator<MCXenoGlobadierComponent>();
        while (query.MoveNext(out var spitter, out var globadier))
        {
            var stock = RefillStock(ref globadier.Stock, ref globadier.NextRefill, globadier.Capacity, Refill);
            var acid = RefillStock(ref globadier.AcidMines, ref globadier.NextAcidMine, MaxAcidMines, AcidMineRefill);
            var gas = RefillStock(ref globadier.GasMines, ref globadier.NextGasMine, MaxGasMines, GasMineRefill);

            if (stock || acid || gas)
                Dirty(spitter, globadier);
        }
    }

    private bool RefillStock(ref int stock, ref TimeSpan nextRefill, int capacity, TimeSpan interval)
    {
        if (stock >= capacity || _timing.CurTime < nextRefill)
            return false;

        stock++;
        nextRefill += interval;
        return true;
    }
}
