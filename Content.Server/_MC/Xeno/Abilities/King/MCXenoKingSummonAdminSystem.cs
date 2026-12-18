using Content.Server.Chat.Managers;
using Content.Shared._MC.Xeno.Abilities.King;

namespace Content.Server._MC.Xeno.Abilities.King;

/// <summary>
/// Alerts moderators when Psychic Summon starts and includes the command to cancel it.
/// </summary>
public sealed class MCXenoKingSummonAdminSystem : EntitySystem
{
    [Dependency] private readonly IChatManager _chat = null!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MCXenoKingSummonStartedEvent>(OnSummonStarted);
    }

    private void OnSummonStarted(ref MCXenoKingSummonStartedEvent args)
    {
        var command = $"mc_cancel_psychic_summon {args.King}";
        _chat.SendAdminAlert(Loc.GetString("mc-xeno-king-summon-admin-start",
            ("king", ToPrettyString(args.King)), ("command", command)));
    }
}
