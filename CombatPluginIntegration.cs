using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Services;

namespace GuildhestLooper;

/// <summary>
/// Coordinates the original BossMod/VBM autorotation through its public Dalamud IPC.
/// Guildhest Looper uses VBM Default for job rotations and VBM AI for automated targeting
/// and movement. Rotation Solver Reborn is not required.
/// </summary>
internal sealed class CombatPluginIntegration
{
    private static readonly string[] BossModPrefixes = ["BossMod.", "BossModReborn."];
    private static readonly string[] DefaultPresetNames = ["VBM Default", "Default"];
    private static readonly string[] AiPresetNames = ["VBM AI", "VBM Multibox"];

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IPluginLog log;

    private ICallGateSubscriber<string, string>? bossModGetPreset;
    private ICallGateSubscriber<List<string>>? bossModGetActiveList;
    private ICallGateSubscriber<List<string>, bool>? bossModSetActiveList;
    private ICallGateSubscriber<IReadOnlyList<string>, bool, List<string>>? bossModConfiguration;

    private readonly Dictionary<string, (string Previous, string Forced)> aiConfigOverrides = new(StringComparer.OrdinalIgnoreCase);
    private bool vnavMovementSuppressed;
    private bool aiPausedForTankDeparture;
    private string? bossModDefaultPreset;
    private string? bossModAiPreset;
    private bool bossModChangedByUs;
    private List<string> previousBossModPresets = [];

    private List<string> RequiredPresets =>
        [bossModDefaultPreset!, bossModAiPreset!];

    // The separate VBM AI preset contains its own AutoTarget module. Global
    // AIConfig.Enabled only controls VBM Multibox, so remove VBM AI while waiting.
    private List<string> DesiredPresets =>
        aiPausedForTankDeparture ? [bossModDefaultPreset!] : RequiredPresets;

    public string BossModStatus { get; private set; } = "Checking...";
    public string DependencyWarning { get; private set; } = string.Empty;
    public bool BossModReady { get; private set; }
    public bool DependenciesReady => BossModReady;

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

        if (!BossModReady)
        {
            DependencyWarning = BossModStatus switch
            {
                "Detected, but VBM Default preset is missing" =>
                    "BossMod is loaded, but its VBM Default autorotation preset was not found. Update the original BossMod/VBM plugin and verify that its default rotation presets are installed.",
                "Detected, but VBM AI preset is missing" =>
                    "BossMod is loaded, but its VBM AI preset was not found. This BossMod build cannot provide the required automatic targeting and movement preset through the supported IPC.",
                "Detected, but active-preset IPC is unavailable" =>
                    "BossMod is loaded, but its public preset activation IPC is unavailable. Update BossMod/VBM.",
                _ =>
                    "Required combat plugin unavailable: original BossMod/VBM. Install, enable, and load BossMod with the VBM Default and VBM AI presets."
            };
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
            if (!EnsureRequiredPresets(out message) || !EnsureAllAiFeaturesEnabled(out message))
            {
                Restore();
                DependencyWarning = message;
                return false;
            }

            message = $"BossMod autorotation and all AI controls are ready ({bossModDefaultPreset} + {bossModAiPreset}).";
            return true;
        }
        catch (Exception ex)
        {
            message = "Could not activate BossMod autorotation and AI. Check that the original BossMod/VBM plugin is enabled and up to date.";
            log.Error(ex, "Failed to prepare BossMod autorotation and AI.");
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

        try
        {
            if (!EnsureRequiredPresets(out message))
                return false;
            return EnsureAllAiFeaturesEnabled(out message);
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to verify or reactivate BossMod presets.");
            message = "BossMod autorotation or AI stopped responding. Re-enable or update BossMod before queueing.";
            BossModStatus = "Not responding";
            DependencyWarning = message;
            return false;
        }
    }

    private bool EnsureRequiredPresets(out string message)
    {
        message = string.Empty;
        if (bossModGetActiveList?.HasFunction != true || bossModSetActiveList?.HasFunction != true)
        {
            message = "BossMod preset activation is unavailable. Update the original BossMod/VBM plugin.";
            BossModStatus = "Preset activation unavailable";
            DependencyWarning = message;
            return false;
        }

        var desired = DesiredPresets;
        var active = bossModGetActiveList.InvokeFunc() ?? [];
        if (SamePresetSet(active, desired))
        {
            BossModStatus = aiPausedForTankDeparture
                ? $"Available — {bossModDefaultPreset} active; {bossModAiPreset} paused for tank departure"
                : $"Available — {bossModDefaultPreset} + {bossModAiPreset} active";
            DependencyWarning = string.Empty;
            return true;
        }

        if (!bossModChangedByUs)
        {
            previousBossModPresets = [.. active];
            bossModChangedByUs = true;
        }

        if (!bossModSetActiveList.InvokeFunc(desired))
        {
            message = $"BossMod could not activate both required presets: {string.Join(" + ", desired)}.";
            BossModStatus = "Failed to activate VBM presets";
            DependencyWarning = message;
            return false;
        }

        var verified = bossModGetActiveList.InvokeFunc() ?? [];
        if (!SamePresetSet(verified, desired))
        {
            message = "BossMod accepted the preset activation request but did not report both VBM Default and VBM AI as active.";
            BossModStatus = "Preset activation could not be verified";
            DependencyWarning = message;
            return false;
        }

        BossModStatus = aiPausedForTankDeparture
            ? $"Available — {bossModDefaultPreset} active; {bossModAiPreset} paused for tank departure"
            : $"Available — {bossModDefaultPreset} + {bossModAiPreset} active";
        DependencyWarning = string.Empty;
        log.Information("Activated BossMod combat presets: {Presets}.", string.Join(" + ", desired));
        return true;
    }

    private bool EnsureAllAiFeaturesEnabled(out string message)
    {
        message = string.Empty;
        if (bossModConfiguration?.HasFunction != true)
        {
            message = "BossMod AI configuration IPC is unavailable. Update the original BossMod/VBM plugin.";
            BossModStatus = "AI configuration IPC unavailable";
            DependencyWarning = message;
            return false;
        }

        // Original VBM exposes Enable AI, Disable movement, and Disable auto-target.
        // Some compatible builds expose the inverse AllowActions and ManualTarget2 controls.
        var desiredAiEnabled = !aiPausedForTankDeparture;
        var foundEnabled = TryForceAiConfig("Enabled", desiredAiEnabled, out var enabledFound, out message);
        if (!foundEnabled || !enabledFound)
        {
            message = string.IsNullOrEmpty(message)
                ? "BossMod did not expose AIConfig.Enabled; automatic movement cannot be controlled safely."
                : message;
            BossModStatus = "Could not force global AI on";
            DependencyWarning = message;
            return false;
        }

        if (!TryForceAiConfig("ForbidMovement", vnavMovementSuppressed, out var movementFound, out message))
            return false;

        var forbidActionsOk = TryForceAiConfig("ForbidActions", aiPausedForTankDeparture, out var forbidActionsFound, out message);
        if (!forbidActionsOk)
            return false;

        var allowActionsOk = TryForceAiConfig("AllowActions", !aiPausedForTankDeparture, out var allowActionsFound, out message);
        if (!allowActionsOk)
            return false;

        if (!aiPausedForTankDeparture && !forbidActionsFound && !allowActionsFound)
        {
            message = "BossMod did not expose an auto-target/action control (ForbidActions or AllowActions). Automatic target selection cannot be guaranteed.";
            BossModStatus = "AI auto-target control unavailable";
            DependencyWarning = message;
            return false;
        }

        if (!TryForceAiConfig("ManualTarget2", false, out _, out message))
            return false;

        var controls = new List<string>
        {
            aiPausedForTankDeparture ? "Global AI Paused (waiting for party tank)" : "Global AI On"
        };
        if (movementFound) controls.Add(vnavMovementSuppressed ? "Movement suppressed for VNAV" : "Movement On");
        if (aiPausedForTankDeparture)
            controls.Add("VBM AI preset paused (auto-target off)");
        else if (forbidActionsFound || allowActionsFound)
            controls.Add("Auto-target/actions On");
        BossModStatus = $"Available — {bossModDefaultPreset} + {bossModAiPreset}; {string.Join(", ", controls)}";
        DependencyWarning = string.Empty;
        return true;
    }

    public bool SetOpeningAiPaused(bool paused, out string message)
    {
        message = string.Empty;
        if (bossModConfiguration?.HasFunction != true)
        {
            message = "BossMod AI configuration IPC is unavailable.";
            return false;
        }

        var previousPauseState = aiPausedForTankDeparture;
        aiPausedForTankDeparture = paused;

        if (!EnsureRequiredPresets(out message))
        {
            RestoreOpeningAiPauseState(previousPauseState);
            return false;
        }

        // Keep auto-targeting disabled during the wait; movement stays suppressed
        // by the opening-wait/VNAV handoff code.
        if (!TryForceAiConfig("ForbidActions", paused, out _, out message))
        {
            RestoreOpeningAiPauseState(previousPauseState);
            return false;
        }

        if (!TryForceAiConfig("Enabled", !paused, out var fieldFound, out message) || !fieldFound)
        {
            if (string.IsNullOrWhiteSpace(message))
                message = "BossMod did not expose AIConfig.Enabled; the opening AI pause cannot be verified.";
            RestoreOpeningAiPauseState(previousPauseState);
            return false;
        }

        log.Information(
            "BossMod global AI and the separate VBM AI auto-target preset were {State} for the non-tank opening wait.",
            paused ? "paused" : "resumed");
        return true;
    }

    private void RestoreOpeningAiPauseState(bool previousPauseState)
    {
        aiPausedForTankDeparture = previousPauseState;

        if (!EnsureRequiredPresets(out var presetMessage))
            log.Warning("Could not restore the previous BossMod preset selection after an opening AI state change failed: {Reason}", presetMessage);

        _ = TryForceAiConfig("ForbidActions", previousPauseState, out _, out var targetMessage);
        if (!string.IsNullOrWhiteSpace(targetMessage))
            log.Warning("Could not restore BossMod auto-target state after an opening state change failed: {Reason}", targetMessage);

        _ = TryForceAiConfig("Enabled", !previousPauseState, out _, out var enabledMessage);
        if (!string.IsNullOrWhiteSpace(enabledMessage))
            log.Warning("Could not restore BossMod global AI after an opening state change failed: {Reason}", enabledMessage);
    }

    public bool SetVnavMovementSuppressed(bool suppressed, out string message)
    {
        vnavMovementSuppressed = suppressed;
        if (bossModConfiguration?.HasFunction != true)
        {
            message = "BossMod AI configuration IPC is unavailable.";
            return false;
        }

        if (!TryForceAiConfig("ForbidMovement", suppressed, out var found, out message))
            return false;

        if (!found)
        {
            message = "BossMod does not expose AIConfig.ForbidMovement; VNAV and BossMod movement cannot be coordinated safely.";
            return false;
        }

        return true;
    }

    private bool TryForceAiConfig(string field, bool desired, out bool fieldFound, out string message)
    {
        fieldFound = false;
        message = string.Empty;

        if (!TryReadAiConfig(field, out var current))
            return true; // Not every BossMod build exposes the same optional AI fields.

        fieldFound = true;
        var forced = desired.ToString();
        if (aiConfigOverrides.TryGetValue(field, out var existing))
            aiConfigOverrides[field] = (existing.Previous, forced);
        else
            aiConfigOverrides[field] = (current, forced);

        if (current.Equals(forced, StringComparison.OrdinalIgnoreCase))
            return true;

        var response = bossModConfiguration!.InvokeFunc(
            new List<string> { "AIConfig", field, forced }, false) ?? [];

        if (response.Count > 0)
        {
            message = $"BossMod rejected AIConfig.{field}={forced}: {string.Join("; ", response)}";
            BossModStatus = $"Failed to enable AI setting: {field}";
            DependencyWarning = message;
            return false;
        }

        if (!TryReadAiConfig(field, out var verified) ||
            !verified.Equals(forced, StringComparison.OrdinalIgnoreCase))
        {
            message = $"BossMod did not retain AIConfig.{field}={forced}.";
            BossModStatus = $"Could not verify AI setting: {field}";
            DependencyWarning = message;
            return false;
        }

        log.Information("Forced BossMod AIConfig.{Field}={Value} for Guildhest Looper.", field, forced);
        return true;
    }

    private bool TryReadAiConfig(string field, out string value)
    {
        value = string.Empty;
        if (bossModConfiguration?.HasFunction != true)
            return false;

        var response = bossModConfiguration.InvokeFunc(new List<string> { "AIConfig", field }, false);
        if (response is { Count: 1 } && bool.TryParse(response[0], out var parsed))
        {
            value = parsed.ToString();
            return true;
        }

        return false;
    }

    public void Restore()
    {
        var expectedActivePresets = aiPausedForTankDeparture
            ? new List<string> { bossModDefaultPreset! }
            : RequiredPresets;

        RestoreAiConfiguration();

        if (bossModChangedByUs)
        {
            try
            {
                if (bossModGetActiveList?.HasFunction == true && bossModSetActiveList?.HasFunction == true)
                {
                    var current = bossModGetActiveList.InvokeFunc() ?? [];
                    if (SamePresetSet(current, expectedActivePresets))
                    {
                        _ = bossModSetActiveList.InvokeFunc(previousBossModPresets);
                        log.Information("Restored the previous BossMod preset selection.");
                    }
                    else
                    {
                        log.Information("Left BossMod presets unchanged on stop because the active selection was modified outside Guildhest Looper.");
                    }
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
        bossModGetPreset = null;
        bossModGetActiveList = null;
        bossModSetActiveList = null;
        bossModConfiguration = null;
        bossModDefaultPreset = null;
        bossModAiPreset = null;

        var foundProvider = false;
        foreach (var prefix in BossModPrefixes)
        {
            try
            {
                var getPreset = pluginInterface.GetIpcSubscriber<string, string>(prefix + "Presets.Get");
                var getActiveList = pluginInterface.GetIpcSubscriber<List<string>>(prefix + "Presets.GetActiveList");
                var setActiveList = pluginInterface.GetIpcSubscriber<List<string>, bool>(prefix + "Presets.SetActiveList");
                var configuration = pluginInterface.GetIpcSubscriber<IReadOnlyList<string>, bool, List<string>>(prefix + "Configuration");

                if (!getPreset.HasFunction)
                    continue;

                foundProvider = true;
                if (!getActiveList.HasFunction || !setActiveList.HasFunction || !configuration.HasFunction)
                {
                    BossModStatus = "Detected, but active-preset IPC is unavailable";
                    continue;
                }

                var defaultPreset = FindAvailablePreset(getPreset, DefaultPresetNames);
                if (defaultPreset == null)
                {
                    BossModStatus = "Detected, but VBM Default preset is missing";
                    continue;
                }

                var aiPreset = FindAvailablePreset(getPreset, AiPresetNames);
                if (aiPreset == null)
                {
                    BossModStatus = "Detected, but VBM AI preset is missing";
                    continue;
                }

                bossModGetPreset = getPreset;
                bossModGetActiveList = getActiveList;
                bossModSetActiveList = setActiveList;
                bossModConfiguration = configuration;
                bossModDefaultPreset = defaultPreset;
                bossModAiPreset = aiPreset;
                BossModStatus = $"Available — {defaultPreset} + {aiPreset}";
                return true;
            }
            catch (Exception ex)
            {
                log.Debug(ex, "BossMod IPC probe failed for prefix {Prefix}.", prefix);
            }
        }

        if (!foundProvider)
            BossModStatus = "Not loaded / preset IPC unavailable";
        return false;
    }

    private void RestoreAiConfiguration()
    {
        if (aiConfigOverrides.Count == 0)
        {
            aiPausedForTankDeparture = false;
            vnavMovementSuppressed = false;
            return;
        }

        foreach (var (field, state) in aiConfigOverrides.Reverse())
        {
            try
            {
                if (TryReadAiConfig(field, out var current) &&
                    current.Equals(state.Forced, StringComparison.OrdinalIgnoreCase))
                {
                    var response = bossModConfiguration!.InvokeFunc(
                        new List<string> { "AIConfig", field, state.Previous }, false) ?? [];
                    if (response.Count == 0)
                        log.Information("Restored BossMod AIConfig.{Field} to {Value}.", field, state.Previous);
                    else
                        log.Warning("Could not restore BossMod AIConfig.{Field}: {Reason}", field, string.Join("; ", response));
                }
                else
                {
                    log.Information("Left BossMod AIConfig.{Field} unchanged because another setting change was detected.", field);
                }
            }
            catch (Exception ex)
            {
                log.Warning(ex, "Could not restore BossMod AIConfig.{Field}.", field);
            }
        }

        aiConfigOverrides.Clear();
        vnavMovementSuppressed = false;
        aiPausedForTankDeparture = false;
    }

    private static string? FindAvailablePreset(ICallGateSubscriber<string, string> getPreset, IEnumerable<string> candidates)
    {
        foreach (var candidate in candidates)
        {
            try
            {
                var serializedPreset = getPreset.InvokeFunc(candidate);
                if (!string.IsNullOrWhiteSpace(serializedPreset))
                    return candidate;
            }
            catch
            {
                // The next preset name is a compatibility fallback.
            }
        }

        return null;
    }

    private static bool SamePresetSet(IReadOnlyCollection<string> left, IReadOnlyCollection<string> right)
        => left.Count == right.Count &&
           left.All(item => right.Contains(item, StringComparer.OrdinalIgnoreCase));
}
