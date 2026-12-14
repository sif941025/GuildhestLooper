using Dalamud.Game.Command;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;

namespace PoeticsFactory;

/// <summary>
/// Optional integration with NightmareXIV's Stylist plugin.
/// </summary>
internal sealed class StylistIntegration
{
    private readonly ICommandManager commandManager;
    private readonly IPluginLog log;
    private readonly ICallGateSubscriber<bool> isBusy;
    private DateTime requestedAtUtc = DateTime.MinValue;
    private bool updateRequested;
    private bool observedBusy;

    public bool IsAvailable =>
        commandManager.Commands.Keys.Any(key => string.Equals(key, "/stylist", StringComparison.OrdinalIgnoreCase))
        && isBusy.HasFunction;

    public bool IsUpdatePending => updateRequested;
    public string Status { get; private set; } = "Optional — Stylist is not detected.";

    public StylistIntegration(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        IPluginLog log)
    {
        this.commandManager = commandManager;
        this.log = log;
        isBusy = pluginInterface.GetIpcSubscriber<bool>("Stylist.IsBusy");
        RefreshStatus();
    }

    public void RefreshStatus()
    {
        if (!IsAvailable)
        {
            Status = "Optional — install and load NightmareXIV Stylist to enable gearset updates.";
            return;
        }

        if (!updateRequested)
            Status = "Ready — Stylist command and busy-status IPC are available.";
    }

    public bool TryBeginUpdateAll(out string message)
    {
        message = string.Empty;
        if (!IsAvailable)
        {
            RefreshStatus();
            message = "Stylist is not loaded. Install NightmareXIV Stylist and make sure /stylist is registered.";
            return false;
        }

        if (updateRequested)
        {
            message = "A Stylist gearset update is already running.";
            return false;
        }

        try
        {
            commandManager.ProcessCommand("/stylist all");
            requestedAtUtc = DateTime.UtcNow;
            observedBusy = false;
            updateRequested = true;
            Status = "Stylist update requested — checking gearsets...";
            message = Status;
            log.Information("Requested a Stylist update for all gearsets.");
            return true;
        }
        catch (Exception ex)
        {
            Status = "Could not dispatch /stylist all.";
            message = Status;
            log.Warning(ex, "Could not start Stylist gearset update.");
            return false;
        }
    }

    public void Update()
    {
        if (!updateRequested)
            return;

        var now = DateTime.UtcNow;
        if (now - requestedAtUtc > TimeSpan.FromMinutes(2))
        {
            updateRequested = false;
            Status = "Stylist status timed out. Check Stylist and Dalamud logs.";
            log.Warning("Stylist update status timed out after 2 minutes.");
            return;
        }

        try
        {
            if (isBusy.InvokeFunc())
            {
                observedBusy = true;
                Status = "Stylist is updating gearsets...";
                return;
            }

            // Stylist can finish immediately when no gearset needs updating.
            if (observedBusy || now - requestedAtUtc >= TimeSpan.FromSeconds(2))
            {
                updateRequested = false;
                Status = observedBusy
                    ? "Stylist finished updating gearsets."
                    : "Stylist command completed — no pending work was reported.";
                log.Information("Stylist gearset update finished. Busy state observed: {ObservedBusy}.", observedBusy);
            }
        }
        catch (Exception ex)
        {
            updateRequested = false;
            Status = "Stylist IPC failed while checking update status.";
            log.Warning(ex, "Stylist IsBusy IPC failed.");
        }
    }
}
