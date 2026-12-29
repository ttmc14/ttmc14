using Content.Shared._MC.Power.Battery.Components;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._MC.Power.Battery;

public sealed partial class MCBatteryRechargeSystem : EntitySystem
{
    [Dependency] private INetManager _net = null!;
    [Dependency] private IGameTiming _timing = null!;
    [Dependency] private MCBatterySystem _battery = null!;

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var time = _timing.CurTime;
        var query = EntityQueryEnumerator<MCBatteryRechargeComponent, MCBatteryComponent>();
        while (query.MoveNext(out var uid, out var component, out var batteryComponent))
        {
            if (component.TimeNext > time)
                continue;

            component.TimeNext = time + component.TimeInterval;
            Dirty(uid, component);

            _battery.AddCharge((uid, batteryComponent), component.Amount);
        }
    }
}
