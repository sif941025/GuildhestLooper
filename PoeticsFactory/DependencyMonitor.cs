using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace PoeticsFactory;

internal sealed class DependencyMonitor : IDisposable
{
    private readonly CombatPluginIntegration combat;
    private readonly VnavIntegration vnav;
    private readonly ICommandManager commandManager;
    private readonly IPluginLog log;
    private bool textAdvanceEnableRequested;

    public string BossModStatus => combat.BossModStatus;
    public bool BossModReady => combat.BossModReady;
    public string VnavStatus => vnav.Status;
    public bool VnavReady => vnav.IsAvailable;
    public bool TextAdvanceReady { get; private set; }
    public string TextAdvanceStatus { get; private set; } = "Checking /at command...";
    public bool AutomationDependenciesReady => BossModReady && VnavReady && TextAdvanceReady;

    public DependencyMonitor(IDalamudPluginInterface pluginInterface, ICommandManager commandManager, IPluginLog log)
    {
        this.commandManager = commandManager;
        this.log = log;
        combat = new CombatPluginIntegration(pluginInterface, log);
        vnav = new VnavIntegration(pluginInterface, log);
    }

    public void Refresh()
    {
        combat.RefreshStatus();
        vnav.RefreshStatus();
        TextAdvanceReady = commandManager.Commands.Keys.Any(key => string.Equals(key, "/at", StringComparison.OrdinalIgnoreCase));

        if (!TextAdvanceReady)
        {
            textAdvanceEnableRequested = false;
            TextAdvanceStatus = "Not loaded — /at command is not registered";
            return;
        }

        if (!textAdvanceEnableRequested)
        {
            try
            {
                commandManager.ProcessCommand("/at y");
                textAdvanceEnableRequested = true;
                TextAdvanceStatus = "Loaded — enable command sent; runtime state is not externally verifiable";
                log.Information("Sent TextAdvance enable command (/at y).");
            }
            catch (Exception ex)
            {
                TextAdvanceStatus = "Loaded — failed to send /at y";
                log.Warning(ex, "Could not send the TextAdvance enable command.");
            }
        }
        else
        {
            TextAdvanceStatus = "Loaded — enable command sent";
        }
    }

    public bool TryEnableCombat(out string message) => combat.TryEnableForLoop(out message);
    public bool EnsureCombat(out string message) => combat.EnsureLoopModes(out message);
    public bool SetVnavMovementSuppressed(bool suppressed, out string message) => combat.SetVnavMovementSuppressed(suppressed, out message);
    public bool SetVnavActionsSuppressed(bool suppressed, out string message) => combat.SetVnavActionsSuppressed(suppressed, out message);
    public bool VnavOwnsMovement => vnav.IsOwnedMovement;
    public bool VnavIsMoving => vnav.IsMoving;
    public bool VnavNavmeshReady => vnav.IsNavmeshReady;
    public bool TryVnavMoveCloseTo(System.Numerics.Vector3 destination, float range, out string message)
        => vnav.TryMoveCloseTo(destination, range, out message);
    public void RequestStopVnav() => vnav.RequestStop();
    public void ForgetOwnedVnavMovement() => vnav.ForgetOwnedMovement();
    public void TickVnav() => vnav.Tick();
    public void RestoreCombat() => combat.Restore();

    public void Dispose()
    {
        vnav.RequestStop();
        combat.Restore();
    }
}