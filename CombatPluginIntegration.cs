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

    private string? bossModDefaultPreset;
    private string? bossModAiPreset;
    private bool bossModChangedByUs;
    private List<string> previousBossModPresets = [];

    private List<string> RequiredPresets =>
        [bossModDefaultPreset!, bossModAiPreset!];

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
        DependenciesReady = BossModReady;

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
            if (!EnsureRequiredPresets(out message))
            {
                Restore();
                DependencyWarning = message;
                return false;
            }

            message = $"BossMod autorotation and AI are ready ({bossModDefaultPreset} + {bossModAiPreset}).";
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
            return EnsureRequiredPresets(out message);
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

        var desired = RequiredPresets;
        var active = bossModGetActiveList.InvokeFunc() ?? [];
        if (SamePresetSet(active, desired))
        {
            BossModStatus = $"Available — {bossModDefaultPreset} + {bossModAiPreset} active";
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

        BossModStatus = $"Available — {bossModDefaultPreset} + {bossModAiPreset} active";
        DependencyWarning = string.Empty;
        log.Information("Activated BossMod combat presets: {DefaultPreset} + {AiPreset}.", bossModDefaultPreset, bossModAiPreset);
        return true;
    }

    public void Restore()
    {
        if (bossModChangedByUs)
        {
            try
            {
                if (bossModGetActiveList?.HasFunction == true && bossModSetActiveList?.HasFunction == true)
                {
                    var current = bossModGetActiveList.InvokeFunc() ?? [];
                    if (SamePresetSet(current, RequiredPresets))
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

                if (!getPreset.HasFunction)
                    continue;

                foundProvider = true;
                if (!getActiveList.HasFunction || !setActiveList.HasFunction)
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
