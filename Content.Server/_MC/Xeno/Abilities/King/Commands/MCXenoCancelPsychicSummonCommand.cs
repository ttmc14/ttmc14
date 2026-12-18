using Content.Server.Administration;
using Content.Shared._MC.Xeno.Abilities.King;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._MC.Xeno.Abilities.King.Commands;

/// <summary>
/// Gives moderators a way to interrupt a Psychic Summon during its windup.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed class MCXenoCancelPsychicSummonCommand : LocalizedCommands
{
    [Dependency] private readonly IEntitySystemManager _systems = null!;

    public override string Command => "mc_cancel_psychic_summon";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1 || !EntityUid.TryParse(args[0], out var king))
        {
            shell.WriteError(Help);
            return;
        }

        if (!_systems.GetEntitySystem<MCXenoKingSystem>().TryCancelPsychicSummon(king))
        {
            shell.WriteError(Loc.GetString("mc-xeno-king-summon-admin-inactive"));
            return;
        }

        shell.WriteLine(Loc.GetString("mc-xeno-king-summon-admin-cancelled"));
    }
}
