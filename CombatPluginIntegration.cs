using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;

namespace GuildhestLooper;

/// <summary>
/// Coordinates the combat plugins through their public Dalamud IPC interfaces.
/// </summary>
internal sealed class CombatPluginIntegration
{
    private const string RsrPrefix = "RotationSolverReborn.";
    private static readonly string[] BossModPrefixes = ["BossMod.", "BossModReborn."];
    private static readonly string[] DefaultPresetNames = ["VBM Default", "Default"];

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IPluginLog log;

    private ICallGateSubscriber<List<string>>? bossModGetActiveList;
    private ICallGateSubscriber<string, bool>? bossModSetActive;
    private ICallGateSubscriber<List<string>, bool>? bossModSetActiveList;
    private ICallGateSubscriber<bool>? bossModAiIsEnabled;
    private ICallGateSubscriber<IReadOnlyList<string>, bool, List<string>>? bossModConfiguration;
    private string? bossModDefaultPreset;

    private ICallGateSubscriber<bool>? rsrIsActive;
    private ICallGateSubscriber<RsrStateCommandType, RsrTargetingType, object>? rsrAutoDutyMode;
    private ICallGateSubscriber<RsrStateCommandType, object>? rsrChangeMode;
    private bool rsrStartedByUs;
    private bool bossModChangedByUs;
    private bool bossModAiStartedByUs;
    private List<string> previousBossModPresets = [];

    public string BossModStatus { get; private set; } = "Checking...";
    public string RsrStatus { get; private set; } = "Checking...";
    public string DependencyWarning { get; private set; } = string.Empty;
    public bool BossModReady { get; private set; }
    public bool RsrReady { get; private set; }
    public bool DependenciesReady { get; private set; }

    public CombatPluginIntegration(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.log = log;
        RefreshStatus();
    }

    public void ReportActivationFailure(string message)
    {
        DependencyWarning = message;
    }

    public bool RefreshStatus()
    {
        BossModReady = DetectBossMod();
        RsrReady = DetectRsr();
        DependenciesReady = BossModReady && RsrReady;

        if (!BossModReady && !RsrReady)
        {
            DependencyWarning = "Required combat plugins are not available: BossMod and Rotation Solver Reborn. Install and enable both in the Dalamud Plugin Installer.";
        }
        else if (!BossModReady)
        {
            DependencyWarning = BossModStatus.StartsWith("Detected,", StringComparison.Ordinal)
                ? "BossMod is detected, but its default preset was not found. Restore the VBM Default preset in BossMod before starting the loop."
                : "Required combat plugin unavailable: BossMod. Install and enable BossMod in the Dalamud Plugin Installer.";
        }
        else if (!RsrReady)
        {
            DependencyWarning = "Required combat plugin unavailable: Rotation Solver Reborn. Install and enable it in the Dalamud Plugin Installer.";
        }
        else
        {
            DependencyWarning = string.Empty;
        }

        return DependenciesReady;
    }

    public bool TryEnableForLoop(out string message)
    {
        message = string.Empty;
        if (!RefreshStatus())
        {
            message = DependencyWarning;
            return false;
        }

        try
        {
            var activePresets = bossModGetActiveList!.InvokeFunc() ?? [];
            if (!activePresets.Contains(bossModDefaultPreset!, StringComparer.OrdinalIgnoreCase))
            {
                previousBossModPresets = [.. activePresets];
                if (!bossModSetActive!.InvokeFunc(bossModDefaultPreset!))
                {
                    message = $"BossMod could not activate its default preset '{bossModDefaultPreset}'.";
                    BossModStatus = "Failed to activate default preset";
                    RefreshStatusAfterFailure(message);
                    BossModStatus = "Failed to activate default preset";
                    return false;
                }

                bossModChangedByUs = true;
            }

            if (!EnsureBossModAiEnabled(out message))
            {
                Restore();
                DependencyWarning = message;
                return false;
            }

            var rsrWasActive = rsrIsActive!.InvokeFunc();
            if (!rsrWasActive)
            {
                rsrAutoDutyMode!.InvokeAction(RsrStateCommandType.AutoDuty, RsrTargetingType.HighMaxHP);
                if (!rsrIsActive.InvokeFunc())
                {
                    message = "Rotation Solver Reborn did not switch to AutoDuty mode.";
                    RsrStatus = "Failed to activate AutoDuty mode";
                    Restore();
                    DependencyWarning = message;
                    RsrStatus = "Failed to activate AutoDuty mode";
                    return false;
                }

                rsrStartedByUs = true;
            }

            UpdateReadyStatuses(rsrWasActive);
            message = "BossMod AI, its default preset, and Rotation Solver Reborn are ready.";
            log.Information("Combat plugins prepared. BossMod preset: {Preset}; BossMod AI: enabled; RSR: {RsrMode}.", bossModDefaultPreset, rsrWasActive ? "already active" : "AutoDuty enabled");
            return true;
        }
        catch (Exception ex)
        {
            message = "Could not activate the required combat plugins. Check that both plugins are enabled and up to date.";
            log.Error(ex, "Failed to prepare combat plugins.");
            Restore();
            RefreshStatus();
            DependencyWarning = message;
            return false;
        }
    }

    public bool EnsureLoopModes(out string message)
    {
        message = string.Empty;
        if (!RefreshStatus())
        {
            message = DependencyWarning;
            return false;
        }

        return EnsureBossModAiEnabled(out message);
    }

    private bool EnsureBossModAiEnabled(out string message)
    {
        message = string.Empty;
        try
        {
            if (bossModAiIsEnabled == null || bossModConfiguration == null ||
                !bossModAiIsEnabled.HasFunction || !bossModConfiguration.HasFunction)
            {
                message = "BossMod AI control is unavailable. Update or re-enable BossMod before running the duty loop.";
                BossModStatus = "AI control unavailable";
                DependencyWarning = message;
                return false;
            }

            if (!bossModAiIsEnabled.InvokeFunc())
            {
                bossModAiStartedByUs = true;
                var response = bossModConfiguration.InvokeFunc(
                    new List<string> { "AIConfig", "Enabled", "true" }, false);

                if (!bossModAiIsEnabled.InvokeFunc())
                {
                    var detail = response.Count > 0 ? $" BossMod response: {string.Join("; ", response)}" : string.Empty;
                    message = "BossMod AI could not be enabled automatically." + detail;
                    BossModStatus = "AI activation failed";
                    DependencyWarning = message;
                    return false;
                }

                log.Information("Enabled BossMod AI for Guildhest Looper.");
            }

            BossModStatus = $"Available — {bossModDefaultPreset}; AI On";
            DependencyWarning = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to enable or verify BossMod AI.");
            message = "BossMod AI could not be enabled. Check that BossMod is updated and responsive.";
            BossModStatus = "AI activation failed";
            DependencyWarning = message;
            return false;
        }
    }

    public bool EnsureRsrActive(out string message)
    {
        message = string.Empty;
        if (!RefreshStatus())
        {
            message = DependencyWarning;
            return false;
        }

        if (!EnsureBossModAiEnabled(out message))
            return false;

        try
        {
            if (!rsrIsActive!.InvokeFunc())
            {
                rsrAutoDutyMode!.InvokeAction(RsrStateCommandType.AutoDuty, RsrTargetingType.HighMaxHP);
                if (!rsrIsActive.InvokeFunc())
                {
                    message = "Rotation Solver Reborn could not be re-enabled in AutoDuty mode.";
                    RsrStatus = "Failed to activate AutoDuty mode";
                    DependencyWarning = message;
                    return false;
                }
                rsrStartedByUs = true;
            }
            RsrStatus = rsrStartedByUs
                ? "Available — AutoDuty mode active"
                : "Available — already active (left unchanged)";
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to verify or re-enable Rotation Solver Reborn.");
            message = "Rotation Solver Reborn is no longer responding. Re-enable it before queueing.";
            RsrStatus = "Not responding";
            DependencyWarning = message;
            return false;
        }
    }

    public void Restore()
    {
        if (bossModAiStartedByUs)
        {
            try
            {
                if (bossModAiIsEnabled?.HasFunction == true && bossModAiIsEnabled.InvokeFunc() &&
                    bossModConfiguration?.HasFunction == true)
                {
                    _ = bossModConfiguration.InvokeFunc(
                        new List<string> { "AIConfig", "Enabled", "false" }, false);
                }
            }
            catch (Exception ex)
            {
                log.Warning(ex, "Could not restore BossMod AI to its previous disabled state.");
            }
            bossModAiStartedByUs = false;
        }

        if (rsrStartedByUs)
        {
            try
            {
                if (rsrChangeMode?.HasAction == true && rsrIsActive?.HasFunction == true && rsrIsActive.InvokeFunc())
                    rsrChangeMode.InvokeAction(RsrStateCommandType.Off);
            }
            catch (Exception ex)
            {
                log.Warning(ex, "Could not turn off the Rotation Solver Reborn mode started by Guildhest Looper.");
            }
            rsrStartedByUs = false;
        }

        if (bossModChangedByUs)
        {
            try
            {
                if (bossModGetActiveList?.HasFunction == true && bossModSetActiveList?.HasFunction == true)
                {
                    var current = bossModGetActiveList.InvokeFunc() ?? [];
                    if (current.Count == 1 && string.Equals(current[0], bossModDefaultPreset, StringComparison.OrdinalIgnoreCase))
                        _ = bossModSetActiveList.InvokeFunc(previousBossModPresets);
                }
            }
            catch (Exception ex)
            {
                log.Warning(ex, "Could not restore the previous BossMod preset selection.");
            }
            bossModChangedByUs = false;
            previousBossModPresets.Clear();
        }

        RefreshStatus();
    }

    private bool DetectBossMod()
    {
        bossModGetActiveList = null;
        bossModSetActive = null;
        bossModSetActiveList = null;
        bossModAiIsEnabled = null;
        bossModConfiguration = null;
        bossModDefaultPreset = null;

        foreach (var prefix in BossModPrefixes)
        {
            try
            {
                var listAll = pluginInterface.GetIpcSubscriber<List<string>>(prefix + "Presets.ListAll");
                var getActiveList = pluginInterface.GetIpcSubscriber<List<string>>(prefix + "Presets.GetActiveList");
                var setActive = pluginInterface.GetIpcSubscriber<string, bool>(prefix + "Presets.SetActive");
                var setActiveList = pluginInterface.GetIpcSubscriber<List<string>, bool>(prefix + "Presets.SetActiveList");
                var aiIsEnabled = pluginInterface.GetIpcSubscriber<bool>(prefix + "AI.IsEnabled");
                var configuration = pluginInterface.GetIpcSubscriber<IReadOnlyList<string>, bool, List<string>>(prefix + "Configuration");
                if (!listAll.HasFunction || !getActiveList.HasFunction || !setActive.HasFunction || !setActiveList.HasFunction ||
                    !aiIsEnabled.HasFunction || !configuration.HasFunction)
                    continue;

                var availablePresets = listAll.InvokeFunc() ?? [];
                var defaultPreset = DefaultPresetNames.FirstOrDefault(candidate => availablePresets.Contains(candidate, StringComparer.OrdinalIgnoreCase));
                if (defaultPreset == null)
                {
                    BossModStatus = "Detected, but no supported default preset was found";
                    continue;
                }

                bossModGetActiveList = getActiveList;
                bossModSetActive = setActive;
                bossModSetActiveList = setActiveList;
                bossModAiIsEnabled = aiIsEnabled;
                bossModConfiguration = configuration;
                bossModDefaultPreset = defaultPreset;
                BossModStatus = $"Available — {defaultPreset}; AI {(aiIsEnabled.InvokeFunc() ? "On" : "Off (will enable)")}";
                return true;
            }
            catch (Exception ex)
            {
                log.Debug(ex, "BossMod IPC probe failed for prefix {Prefix}.", prefix);
            }
        }

        if (BossModStatus != "Detected, but no supported default preset was found")
            BossModStatus = "Not loaded / IPC unavailable";
        return false;
    }

    private bool DetectRsr()
    {
        try
        {
            rsrIsActive = pluginInterface.GetIpcSubscriber<bool>(RsrPrefix + "AutorotationActive");
            rsrAutoDutyMode = pluginInterface.GetIpcSubscriber<RsrStateCommandType, RsrTargetingType, object>(RsrPrefix + "AutodutyChangeOperatingMode");
            rsrChangeMode = pluginInterface.GetIpcSubscriber<RsrStateCommandType, object>(RsrPrefix + "ChangeOperatingMode");

            if (!rsrIsActive.HasFunction || !rsrAutoDutyMode.HasAction || !rsrChangeMode.HasAction)
            {
                RsrStatus = "Not loaded / IPC unavailable";
                return false;
            }

            RsrStatus = rsrIsActive.InvokeFunc()
                ? "Available — already active"
                : "Available — will enable AutoDuty mode";
            return true;
        }
        catch (Exception ex)
        {
            log.Debug(ex, "Rotation Solver Reborn IPC probe failed.");
            RsrStatus = "Not loaded / IPC unavailable";
            return false;
        }
    }

    private void UpdateReadyStatuses(bool rsrWasAlreadyActive)
    {
        BossModStatus = $"Available — {bossModDefaultPreset} active; AI On";
        RsrStatus = rsrWasAlreadyActive
            ? "Available — already active (left unchanged)"
            : "Available — AutoDuty mode active";
        DependencyWarning = string.Empty;
        DependenciesReady = true;
    }

    private void RefreshStatusAfterFailure(string message)
    {
        RefreshStatus();
        DependencyWarning = message;
    }

    // RSR declares StateCommandType as byte and TargetingType as int.
    // Dalamud IPC converts enum arguments by their numeric value across plugin assemblies.
    private enum RsrStateCommandType : byte
    {
        Off = 0,
        Auto = 1,
        TargetOnly = 2,
        Manual = 3,
        AutoDuty = 4,
    }

    private enum RsrTargetingType
    {
        Big = 0,
        Small = 1,
        HighHP = 2,
        LowHP = 3,
        HighHPPercent = 4,
        LowHPPercent = 5,
        HighMaxHP = 6,
        LowMaxHP = 7,
        Nearest = 8,
        Farthest = 9,
    }
}
