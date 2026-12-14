using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;

namespace PoeticsFactory;

internal sealed class DependencyMonitor : IDisposable
{
    private const string TextAdvanceControlName = "PoeticsFactory";
    private const string TextAdvanceIpcNamespace = "TextAdvance.";
    private readonly CombatPluginIntegration combat;
    private readonly VnavIntegration vnav;
    private readonly IPluginLog log;
    private readonly ICallGateSubscriber<string, TextAdvanceTerritoryConfig, bool> enableTextAdvanceControl;
    private readonly ICallGateSubscriber<string, bool> disableTextAdvanceControl;
    private bool textAdvanceControlActive;

    public string BossModStatus => combat.BossModStatus;
    public bool BossModReady => combat.BossModReady;
    public string VnavStatus => vnav.Status;
    public bool VnavReady => vnav.IsAvailable;
    public bool TextAdvanceReady { get; private set; }
    public string TextAdvanceStatus { get; private set; } = "Checking TextAdvance IPC...";
    public bool AutomationDependenciesReady => BossModReady && VnavReady && TextAdvanceReady;

    public DependencyMonitor(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        this.log = log;
        combat = new CombatPluginIntegration(pluginInterface, log);
        vnav = new VnavIntegration(pluginInterface, log);
        enableTextAdvanceControl = pluginInterface.GetIpcSubscriber<string, TextAdvanceTerritoryConfig, bool>(TextAdvanceIpcNamespace + "EnableExternalControl");
        disableTextAdvanceControl = pluginInterface.GetIpcSubscriber<string, bool>(TextAdvanceIpcNamespace + "DisableExternalControl");
    }

    public void Refresh()
    {
        combat.RefreshStatus();
        vnav.RefreshStatus();
        TextAdvanceReady = enableTextAdvanceControl.HasFunction && disableTextAdvanceControl.HasFunction;
        TextAdvanceStatus = TextAdvanceReady
            ? (textAdvanceControlActive ? "Loaded — temporary Poetics Factory control active" : "Loaded — IPC ready; idle state unchanged")
            : "Not loaded or external-control IPC unavailable";
    }

    public bool TryBeginTextAdvanceControl(out string message)
    {
        message = string.Empty;
        Refresh();
        if (!TextAdvanceReady)
        {
            message = "TextAdvance is not loaded or its external-control IPC is unavailable.";
            return false;
        }

        if (textAdvanceControlActive)
        {
            message = "Poetics Factory already owns TextAdvance external control.";
            return true;
        }

        var requested = new TextAdvanceTerritoryConfig
        {
            EnableQuestAccept = null,
            EnableQuestComplete = null,
            EnableRewardPick = null,
            EnableRequestHandin = null,
            EnableCutsceneEsc = true,
            EnableCutsceneSkipConfirm = true,
            EnableTalkSkip = true,
            EnableRequestFill = null,
            EnableAutoInteract = null
        };

        try
        {
            if (!enableTextAdvanceControl.InvokeFunc(TextAdvanceControlName, requested))
            {
                message = "TextAdvance refused external control because another plugin currently owns it.";
                TextAdvanceStatus = message;
                return false;
            }

            textAdvanceControlActive = true;
            TextAdvanceStatus = "Loaded — temporary conversation/cutscene control active";
            log.Information("Acquired TextAdvance external control for the Poetics Factory run.");
            return true;
        }
        catch (Exception ex)
        {
            message = "TextAdvance external-control IPC failed.";
            TextAdvanceStatus = message;
            log.Warning(ex, "Could not acquire TextAdvance external control.");
            return false;
        }
    }

    public void EndTextAdvanceControl()
    {
        if (!textAdvanceControlActive)
            return;

        try
        {
            if (!disableTextAdvanceControl.InvokeFunc(TextAdvanceControlName))
                log.Warning("TextAdvance did not release external control; it may now be owned by another requester.");
        }
        catch (Exception ex)
        {
            log.Warning(ex, "Failed to release TextAdvance external control.");
        }
        finally
        {
            textAdvanceControlActive = false;
            TextAdvanceStatus = TextAdvanceReady ? "Loaded — IPC ready; idle state unchanged" : "Not loaded";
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
        EndTextAdvanceControl();
        vnav.RequestStop();
        combat.Restore();
    }

    private sealed class TextAdvanceTerritoryConfig
    {
        public bool? EnableQuestAccept { get; set; }
        public bool? EnableQuestComplete { get; set; }
        public bool? EnableRewardPick { get; set; }
        public bool? EnableRequestHandin { get; set; }
        public bool? EnableCutsceneEsc { get; set; }
        public bool? EnableCutsceneSkipConfirm { get; set; }
        public bool? EnableTalkSkip { get; set; }
        public bool? EnableRequestFill { get; set; }
        public bool? EnableAutoInteract { get; set; }
    }
}
