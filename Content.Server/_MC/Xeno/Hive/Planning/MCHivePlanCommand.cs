using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._MC.Xeno.Hive.Planning;

[AdminCommand(AdminFlags.Debug)]
public sealed class MCHivePlanCommand : LocalizedEntityCommands
{
    public override string Command => "mc_hive_plan";

    /// <inheritdoc/>
    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 0)
        {
            shell.WriteError(Help);
            return;
        }

        if (shell.Player is not { AttachedEntity: not null } session)
        {
            shell.WriteError(Loc.GetString("shell-only-players-can-run-this-command"));
            return;
        }

        var enabled = EntityManager.System<MCHivePreviewSystem>().Toggle(session);
        shell.WriteLine(Loc.GetString(enabled ? "mc-hive-plan-enabled" : "mc-hive-plan-disabled"));
    }
}
