using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Dalamud.Memory;
using Dalamud.Configuration;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.ClientState.Party;
using Dalamud.Game.Command;
using Dalamud.Game.Text;
using Dalamud.Game.DutyState;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace GuildhestLooper;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/ghl";
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    private readonly IDutyState dutyState;
    private readonly IClientState clientState;
    private readonly IPluginLog log;
    private readonly WindowSystem windowSystem = new("GuildhestLooper");
    private readonly DutyLoopController controller;
    private readonly MainWindow mainWindow;
    private readonly PluginConfiguration configuration;
    private readonly Mutex configurationSaveMutex;

    private bool configurationDirty;
    private DateTime configurationSaveNotBeforeUtc = DateTime.MinValue;
    private DateTime nextConfigurationSaveAttemptUtc = DateTime.MinValue;
    private int configurationSaveFailures;

    private const int ConfigurationSaveDebounceMilliseconds = 400;

    public string Name => "Guildhest Looper";

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        IChatGui chatGui,
        IPluginLog log,
        ICondition condition,
        IObjectTable objectTable,
        ITargetManager targetManager,
        IPartyList partyList,
        IClientState clientState,
        IGameGui gameGui,
        ISigScanner sigScanner,
        IDutyState dutyState)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.dutyState = dutyState;
        this.clientState = clientState;
        this.log = log;

        var configuration = pluginInterface.GetPluginConfig() as PluginConfiguration ?? new PluginConfiguration();
        this.configuration = configuration;
        configurationSaveMutex = new Mutex(false, @"Local\GuildhestLooper.ConfigurationSave");

        // Apply configuration migrations in ascending order so older settings receive
        // every intermediate migration before the current schema is recorded.
        configuration.PreferredCommendationTargets ??= new();
        if (configuration.Version < 4)
        {
            // The untouched legacy default was 15 seconds; preserve custom values.
            if (configuration.RequeueDelaySeconds == 15)
                configuration.RequeueDelaySeconds = 3;
            configuration.Version = 4;
            RequestConfigurationSave();
        }

        if (configuration.Version < 5)
        {
            if (configuration.PreferredCommendationTargets.Count == 0 &&
                !string.IsNullOrWhiteSpace(configuration.PreferredCommendationTarget))
                configuration.PreferredCommendationTargets.Add(configuration.PreferredCommendationTarget.Trim());
            configuration.Version = 5;
            RequestConfigurationSave();
        }

        if (configuration.Version < 6)
        {
            // Previous totals included commendations gained outside Guildhest Looper.
            // Start a clean plugin-only counter and refresh the game-wide baseline.
            foreach (var statistics in configuration.Characters.Values)
            {
                statistics.TotalCommendations = 0;
                statistics.LastKnownPlayerCommendations = 0;
                statistics.HasCommendationBaseline = false;
            }
            configuration.Version = 6;
            RequestConfigurationSave();
        }

        if (configuration.Version < 7)
        {
            // BossMod AI now handles approach movement; turn off native forward Auto-run
            // so it does not compete with the AI. This was previously enabled by default.
            configuration.AutoRunAfterTenSeconds = false;

            // Move the untouched stock re-queue delay from 3s to 1s while preserving custom values.
            if (configuration.RequeueDelaySeconds == 3)
                configuration.RequeueDelaySeconds = 1;

            configuration.Version = 7;
            RequestConfigurationSave();
        }

        if (configuration.Version < 8)
        {
            configuration.UseVnavBossApproach = true;
            configuration.Version = 8;
            RequestConfigurationSave();
        }

        if (configuration.Version < 9)
        {
            configuration.Language ??= "en";
            configuration.Version = 9;
            RequestConfigurationSave();
        }

        if (configuration.Language != "en" && configuration.Language != "zh-TW")
        {
            configuration.Language = "en";
            RequestConfigurationSave();
        }

        RestoreStatisticsBackup(configuration, pluginInterface, log);
        SaveStatisticsBackup(configuration, pluginInterface, log);
        var combatPlugins = new CombatPluginIntegration(pluginInterface, log);
        var vnav = new VnavIntegration(pluginInterface, log);
        controller = new DutyLoopController(
            combatPlugins,
            vnav,
            condition,
            objectTable,
            targetManager,
            partyList,
            clientState,
            gameGui,
            log,
            sigScanner,
            message => chatGui.Print(new XivChatEntry
            {
                Type = XivChatType.Echo,
                Message = message
            }),
            message => NativeChatSender.TrySendPartyMessage(message, log),
            configuration,
            RequestConfigurationSave,
            PersistStatistics);
        mainWindow = new MainWindow(controller, configuration, RequestConfigurationSave);
        windowSystem.AddWindow(mainWindow);

        commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open Guildhest Looper window."
        });

        dutyState.DutyCompleted += OnDutyCompleted;
        clientState.Login += OnClientLogin;
        clientState.Logout += OnClientLogout;
        pluginInterface.UiBuilder.Draw += DrawUI;
        pluginInterface.UiBuilder.OpenMainUi += OpenMainUi;
        pluginInterface.UiBuilder.OpenConfigUi += OpenMainUi;
        log.Information("Guildhest Looper loaded.");
    }

    private void RequestConfigurationSave()
    {
        configurationDirty = true;
        configurationSaveNotBeforeUtc = DateTime.UtcNow.AddMilliseconds(ConfigurationSaveDebounceMilliseconds);
    }

    private void FlushConfigurationSave(bool force = false)
    {
        if (!configurationDirty)
            return;

        var now = DateTime.UtcNow;
        if (!force && now < configurationSaveNotBeforeUtc)
            return;
        if (!force && now < nextConfigurationSaveAttemptUtc)
            return;

        var acquiredMutex = false;
        try
        {
            try
            {
                acquiredMutex = configurationSaveMutex.WaitOne(force ? TimeSpan.FromSeconds(1) : TimeSpan.Zero);
            }
            catch (AbandonedMutexException)
            {
                // The other game client exited while holding the mutex. Ownership is granted to this client.
                acquiredMutex = true;
                log.Warning("Recovered the Guildhest Looper configuration-save mutex after an abandoned owner.");
            }

            if (!acquiredMutex)
            {
                // Another Guildhest Looper instance is saving the shared Dalamud config database.
                nextConfigurationSaveAttemptUtc = now.AddMilliseconds(500);
                return;
            }

            pluginInterface.SavePluginConfig(configuration);
            configurationDirty = false;
            configurationSaveFailures = 0;
            nextConfigurationSaveAttemptUtc = DateTime.MinValue;
        }
        catch (Exception ex)
        {
            configurationSaveFailures++;
            var retryDelaySeconds = Math.Min(8, 1 << Math.Min(configurationSaveFailures - 1, 3));
            nextConfigurationSaveAttemptUtc = now.AddSeconds(retryDelaySeconds);

            var exceptionText = ex.ToString();
            var isDatabaseLock = exceptionText.Contains("database is locked", StringComparison.OrdinalIgnoreCase)
                || exceptionText.Contains("database table is locked", StringComparison.OrdinalIgnoreCase)
                || exceptionText.Contains("SQLITE_BUSY", StringComparison.OrdinalIgnoreCase);

            if (isDatabaseLock)
            {
                if (configurationSaveFailures == 1 || configurationSaveFailures % 5 == 0)
                {
                    log.Warning(ex,
                        "Dalamud's shared SQLite config database is busy (likely another game client). The latest Guildhest Looper config remains queued and will retry in {Delay}s.",
                        retryDelaySeconds);
                }
            }
            else
            {
                log.Error(ex,
                    "Failed to save Guildhest Looper configuration. The latest config remains queued and will retry in {Delay}s.",
                    retryDelaySeconds);
            }
        }
        finally
        {
            if (acquiredMutex)
                configurationSaveMutex.ReleaseMutex();
        }
    }

    private void PersistStatistics()
    {
        SaveStatisticsBackup(configuration, pluginInterface, log);
        RequestConfigurationSave();
        FlushConfigurationSave(force: true);
    }

    private static string GetStatisticsBackupPath(IDalamudPluginInterface pluginInterface)
        => Path.Combine(pluginInterface.GetPluginConfigDirectory(), "statistics-backup.json");

    private static void RestoreStatisticsBackup(PluginConfiguration configuration, IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        try
        {
            var path = GetStatisticsBackupPath(pluginInterface);
            if (!File.Exists(path))
                return;

            var json = File.ReadAllText(path);
            var backup = JsonSerializer.Deserialize<Dictionary<string, CharacterStatistics>>(json);
            if (backup is { Count: > 0 })
            {
                configuration.Characters = backup;
                log.Information("Restored per-character statistics from the independent backup ({Count} characters).", backup.Count);
            }
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to restore the Guildhest Looper statistics backup; keeping Dalamud's saved configuration.");
        }
    }

    private static void SaveStatisticsBackup(PluginConfiguration configuration, IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        try
        {
            var path = GetStatisticsBackupPath(pluginInterface);
            var directory = Path.GetDirectoryName(path)!;
            Directory.CreateDirectory(directory);
            var temporaryPath = path + ".tmp";
            var json = JsonSerializer.Serialize(configuration.Characters);
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, path, true);
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to write the independent Guildhest Looper statistics backup.");
        }
    }

    private void OnCommand(string command, string args)
    {
        mainWindow.IsOpen = !mainWindow.IsOpen;
    }
    private void OpenMainUi()
    {
        mainWindow.IsOpen = true;
    }
    private void OnDutyCompleted(IDutyStateEventArgs args) => controller.OnDutyCompleted();
    private void OnClientLogin() => controller.OnClientLogin();
    private void OnClientLogout(int type, int code) => controller.OnClientLogout(type, code);

    private void DrawUI()
    {
        controller.Update();
        FlushConfigurationSave();
        windowSystem.Draw();
    }

    public void Dispose()
    {
        controller.SetEnabled(false);
        FlushConfigurationSave(force: true);
        configurationSaveMutex.Dispose();
        dutyState.DutyCompleted -= OnDutyCompleted;
        clientState.Login -= OnClientLogin;
        clientState.Logout -= OnClientLogout;
        pluginInterface.UiBuilder.Draw -= DrawUI;
        pluginInterface.UiBuilder.OpenMainUi -= OpenMainUi;
        pluginInterface.UiBuilder.OpenConfigUi -= OpenMainUi;
        commandManager.RemoveHandler(CommandName);
        windowSystem.RemoveAllWindows();
    }
}

internal sealed class DutyLoopController
{
    private const uint UnderTheArmorConditionId = 43;
    private readonly CombatPluginIntegration combatPlugins;
    private readonly ICondition condition;
    private readonly IObjectTable objectTable;
    private readonly ITargetManager targetManager;
    private readonly IGameGui gameGui;
    private ulong lastForcedBossTargetId;
    private readonly IPluginLog log;
    private readonly VnavIntegration vnav;
    private readonly NativeDutyExit nativeDutyExit;
    private readonly AutoCommendation commendation;
    private readonly Func<string, bool> sendPartyMessage;
    private readonly PluginConfiguration configuration;
    private readonly Action saveConfiguration;
    private readonly Action saveStatistics;
    private readonly IClientState clientState;

    private CharacterStatistics? currentCharacterStatistics;
    private ulong currentContentId;
    private DateTime lastQueueRequestUtc = DateTime.MinValue;
    private DateTime requeueAtUtc = DateTime.MinValue;
    private DateTime lastConfirmAttemptUtc = DateTime.MinValue;
    private DateTime leaveDutyAtUtc = DateTime.MinValue;
    private DateTime lastLeaveAttemptUtc = DateTime.MinValue;
    private bool wasInDuty;
    private ulong vnavApproachTargetId;
    private bool vnavApproachCompleted;
    private DateTime vnavNextAttemptUtc = DateTime.MinValue;
    private DateTime vnavMoveStartedAtUtc = DateTime.MinValue;
    private ulong openingTankObjectId;
    private Vector3 openingTankInitialPosition;
    private bool openingTankInitialPositionCaptured;
    private bool openingTankTrackingArmed;
    private bool openingTankDeparted;
    private bool vnavTankOpeningApproach;
    private bool vnavTankOpeningApproachCompleted;
    private Vector3 vnavApproachDestination;
    private float vnavApproachDestinationRange;
    private Vector3 tankOpeningStartPosition;
    private bool tankOpeningStartPositionCaptured;
    private bool waitingForTankDeparture;
    private bool openingAiPausedForTankDeparture;
    private bool confirmClickedForCurrentPop;
    private bool rewardScreenSeen;
    private bool dutyCompletionReported;
    private bool leaveDutyRequested;
    private DateTime nextCombatPluginCheckUtc = DateTime.MinValue;
    private bool waitingForLogin;
    private bool resumeAfterLoginPending;
    private DateTime logoutStartedAtUtc = DateTime.MinValue;
    private DateTime nextResumeAttemptUtc = DateTime.MinValue;
    private DateTime lastResumeWarningUtc = DateTime.MinValue;
    private ulong logoutContentId;
    private DateTime entryMessageSendAtUtc = DateTime.MinValue;
    private DateTime completionMessageSendAtUtc = DateTime.MinValue;

    public bool Enabled { get; private set; }
    public bool VnavBossApproachEnabled
    {
        get => configuration.UseVnavBossApproach;
        set
        {
            configuration.UseVnavBossApproach = value;
            if (!value)
            {
                StopVnavBossApproach();
                RestoreOpeningAiAfterTankWait("VNAV Boss approach was disabled");
            }
            saveConfiguration();
        }
    }
    public bool AutoAcceptDutyPop
    {
        get => configuration.AutoAcceptDutyPop;
        set { configuration.AutoAcceptDutyPop = value; saveConfiguration(); }
    }
    public int RequeueDelaySeconds
    {
        get => configuration.RequeueDelaySeconds;
        set { configuration.RequeueDelaySeconds = Math.Clamp(value, 1, 120); saveConfiguration(); }
    }
    public bool AutoCommendationEnabled
    {
        get => configuration.AutoCommendationEnabled;
        set { configuration.AutoCommendationEnabled = value; saveConfiguration(); }
    }
    public List<string> PreferredCommendationTargets => configuration.PreferredCommendationTargets;

    public void SetPreferredCommendationTargets(IEnumerable<string> targets)
    {
        configuration.PreferredCommendationTargets = targets
            .Select(target => (target ?? string.Empty).Trim())
            .Where(target => !string.IsNullOrWhiteSpace(target))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(7)
            .ToList();
        configuration.PreferredCommendationTarget = configuration.PreferredCommendationTargets.FirstOrDefault() ?? string.Empty;
        saveConfiguration();
    }
    public bool AutoLeaveAfterDuty
    {
        get => configuration.AutoLeaveAfterDuty;
        set
        {
            configuration.AutoLeaveAfterDuty = value;
            if (!value)
                leaveDutyAtUtc = DateTime.MinValue;
            else if (rewardScreenSeen && leaveDutyAtUtc == DateTime.MinValue)
                leaveDutyAtUtc = DateTime.UtcNow.AddSeconds(ExitDelaySeconds);
            saveConfiguration();
        }
    }
    public int ExitDelaySeconds
    {
        get => configuration.ExitDelaySeconds;
        set { configuration.ExitDelaySeconds = Math.Clamp(value, 0, 300); saveConfiguration(); }
    }
    public bool EntryMessageEnabled
    {
        get => configuration.EntryMessageEnabled;
        set { configuration.EntryMessageEnabled = value; saveConfiguration(); }
    }
    public string EntryMessage
    {
        get => configuration.EntryMessage;
        set { configuration.EntryMessage = NormalizeChatText(value); saveConfiguration(); }
    }
    public bool CompletionMessageEnabled
    {
        get => configuration.CompletionMessageEnabled;
        set { configuration.CompletionMessageEnabled = value; saveConfiguration(); }
    }
    public string CompletionMessage
    {
        get => configuration.CompletionMessage;
        set { configuration.CompletionMessage = NormalizeChatText(value); saveConfiguration(); }
    }
    public string CommendationStatus => commendation.Status;
    public string BossModStatus => combatPlugins.BossModStatus;
    public string DependencyWarning => combatPlugins.DependencyWarning;
    public bool BossModReady => combatPlugins.BossModReady;
    public string VnavStatus { get { vnav.RefreshStatus(); return vnav.Status; } }
    public bool VnavReady => vnav.IsAvailable;
    public bool DependenciesReady => combatPlugins.DependenciesReady && (!VnavBossApproachEnabled || vnav.IsAvailable);
    public string Status { get; private set; } = "Stopped";
    public int CompletedRuns => currentCharacterStatistics?.CompletedRuns ?? 0;

    public void ResetCurrentCharacterStatistics()
    {
        if (currentCharacterStatistics == null)
            return;

        currentCharacterStatistics.CompletedRuns = 0;
        currentCharacterStatistics.TotalCommendations = 0;
        // Keep the game-wide commendation baseline so resetting does not count old commendations again.
        saveStatistics();
        log.Information("Reset statistics for the current character.");
    }
    public int TotalCommendations => currentCharacterStatistics?.TotalCommendations ?? 0;
    public double AverageCommendationsReceivedPerDuty => CompletedRuns > 0
        ? (double)TotalCommendations / CompletedRuns
        : 0;

    public DutyLoopController(
        CombatPluginIntegration combatPlugins,
        VnavIntegration vnav,
        ICondition condition,
        IObjectTable objectTable,
        ITargetManager targetManager,
        IPartyList partyList,
        IClientState clientState,
        IGameGui gameGui,
        IPluginLog log,
        ISigScanner sigScanner,
        Action<string> echoMessage,
        Func<string, bool> sendPartyMessage,
        PluginConfiguration configuration,
        Action saveConfiguration,
        Action saveStatistics)
    {
        this.combatPlugins = combatPlugins;
        this.condition = condition;
        this.objectTable = objectTable;
        this.targetManager = targetManager;
        this.gameGui = gameGui;
        this.log = log;
        this.clientState = clientState;
        this.sendPartyMessage = sendPartyMessage;
        this.configuration = configuration;
        this.saveConfiguration = saveConfiguration;
        this.saveStatistics = saveStatistics;
        this.vnav = vnav;
        nativeDutyExit = new NativeDutyExit(log);
        commendation = new AutoCommendation(sigScanner, partyList, objectTable, clientState, log, echoMessage);
    }

    public void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            var wasEnabled = Enabled;
            Enabled = false;
            vnav.RequestStop();
            combatPlugins.SetVnavMovementSuppressed(false, out _);
            waitingForTankDeparture = false;
            openingAiPausedForTankDeparture = false;
            combatPlugins.Restore();
            lastQueueRequestUtc = DateTime.MinValue;
            requeueAtUtc = DateTime.MinValue;
            lastConfirmAttemptUtc = DateTime.MinValue;
            lastLeaveAttemptUtc = DateTime.MinValue;
            confirmClickedForCurrentPop = false;
            entryMessageSendAtUtc = DateTime.MinValue;
            completionMessageSendAtUtc = DateTime.MinValue;
            lastForcedBossTargetId = 0;
            ResetVnavApproachState();
            waitingForLogin = false;
            resumeAfterLoginPending = false;
            logoutStartedAtUtc = DateTime.MinValue;
            logoutContentId = 0;
            nextResumeAttemptUtc = DateTime.MinValue;
            Status = "Stopped";
            if (wasEnabled)
                log.Information("Guildhest Looper stopped.");
            return;
        }

        if (Enabled)
            return;

        if (!clientState.IsLoggedIn)
        {
            Enabled = true;
            waitingForLogin = true;
            logoutStartedAtUtc = DateTime.UtcNow;
            logoutContentId = currentContentId;
            Status = "Enabled — waiting for character login";
            log.Information("Guildhest Looper enabled while logged out; it will initialize after the character logs in.");
            return;
        }

        if (VnavBossApproachEnabled && !vnav.IsAvailable)
        {
            Enabled = false;
            Status = "Cannot start: vnavmesh is not loaded";
            log.Warning("Guildhest Looper start blocked because VNAV boss approach is enabled but vnavmesh IPC is unavailable.");
            return;
        }

        if (!combatPlugins.TryEnableForLoop(out var activationMessage))
        {
            Enabled = false;
            Status = "Cannot start: required combat plugins are unavailable or could not be activated";
            log.Warning("Guildhest Looper start blocked: {Reason}", activationMessage);
            return;
        }

        Enabled = true;
        lastQueueRequestUtc = DateTime.MinValue;
        requeueAtUtc = DateTime.MinValue;
        lastConfirmAttemptUtc = DateTime.MinValue;
        lastLeaveAttemptUtc = DateTime.MinValue;
        confirmClickedForCurrentPop = false;
        wasInDuty = condition[ConditionFlag.BoundByDuty];
        ResetVnavApproachState();
        rewardScreenSeen = false;
        dutyCompletionReported = false;
        leaveDutyRequested = false;
        leaveDutyAtUtc = DateTime.MinValue;
        commendation.ResetDuty();
        Status = wasInDuty ? "Already in a duty; VNAV will approach the Boss" : "Ready to queue";
        if (wasInDuty)
            BeginOpeningTankWaitIfNeeded();
        nextCombatPluginCheckUtc = DateTime.UtcNow.AddSeconds(3);
        log.Information("Guildhest Looper started. {CombatStatus}", activationMessage);
    }

    public void OnDutyCompleted()
    {
        if (!Enabled || waitingForLogin || !clientState.IsLoggedIn)
            return;

        dutyCompletionReported = true;
        StartPostDutyAutomation(DateTime.UtcNow);
        log.Information("Dalamud reported that the duty was completed.");
    }

    public unsafe void OnClientLogout(int type, int code)
    {
        if (!Enabled || waitingForLogin)
            return;

        waitingForLogin = true;
        resumeAfterLoginPending = false;
        vnav.RequestStop();
        combatPlugins.SetVnavMovementSuppressed(false, out _);
        RestoreOpeningAiAfterTankWait("character logout");
        ResetVnavApproachState();
        entryMessageSendAtUtc = DateTime.MinValue;
        completionMessageSendAtUtc = DateTime.MinValue;
        logoutStartedAtUtc = DateTime.UtcNow;
        logoutContentId = currentContentId;

        // Capture the identity at the logout boundary rather than relying only on the previous UI tick.
        var playerState = PlayerState.Instance();
        if (playerState != null && playerState->IsLoaded && playerState->ContentId != 0)
            logoutContentId = playerState->ContentId;
        nextResumeAttemptUtc = DateTime.MinValue;
        Status = "Logged out / disconnected — waiting for the same character to reconnect";
        log.Information("Paused the duty loop for character logout. Type: {Type}; code: {Code}; content ID: {ContentId:X16}. The loop remains enabled and will resume after login.", type, code, logoutContentId);
    }

    public void OnClientLogin()
    {
        if (!Enabled || !waitingForLogin)
            return;

        var now = DateTime.UtcNow;
        var pausedDuration = logoutStartedAtUtc == DateTime.MinValue ? TimeSpan.Zero : now - logoutStartedAtUtc;
        ShiftDeadline(ref lastQueueRequestUtc, pausedDuration);
        ShiftDeadline(ref requeueAtUtc, pausedDuration);
        ShiftDeadline(ref lastConfirmAttemptUtc, pausedDuration);
        ShiftDeadline(ref leaveDutyAtUtc, pausedDuration);
        ShiftDeadline(ref lastLeaveAttemptUtc, pausedDuration);
        ShiftDeadline(ref nextCombatPluginCheckUtc, pausedDuration);

        waitingForLogin = false;
        resumeAfterLoginPending = true;
        nextResumeAttemptUtc = now.AddSeconds(1);
        lastResumeWarningUtc = DateTime.MinValue;
        Status = "Reconnected — waiting for character data and combat plugins";
        log.Information("Character login detected after {PauseSeconds:F1}s. Guildhest Looper will resume after the game and combat plugins are ready.", pausedDuration.TotalSeconds);
    }

    private static void ShiftDeadline(ref DateTime deadline, TimeSpan duration)
    {
        if (deadline != DateTime.MinValue && duration > TimeSpan.Zero)
            deadline = deadline.Add(duration);
    }

    private unsafe bool TryResumeAfterLogin(DateTime now)
    {
        if (!resumeAfterLoginPending || !clientState.IsLoggedIn)
            return false;

        if (now < nextResumeAttemptUtc)
            return false;

        var playerState = PlayerState.Instance();
        if (objectTable.LocalPlayer == null || playerState == null || !playerState->IsLoaded || playerState->ContentId == 0)
        {
            Status = "Reconnected — waiting for the local character to finish loading";
            nextResumeAttemptUtc = now.AddSeconds(1);
            return false;
        }

        var contentId = playerState->ContentId;
        if (logoutContentId != 0 && contentId != logoutContentId)
        {
            log.Warning("Automatic resume cancelled because a different character logged in. Previous content ID: {PreviousContentId:X16}; current content ID: {CurrentContentId:X16}.", logoutContentId, contentId);
            SetEnabled(false);
            Status = "Stopped — a different character logged in; enable the loop manually if desired";
            return false;
        }

        if (condition[ConditionFlag.BetweenAreas])
        {
            Status = "Reconnected — waiting for area loading";
            nextResumeAttemptUtc = now.AddSeconds(1);
            return false;
        }

        if (VnavBossApproachEnabled && !vnav.IsAvailable)
        {
            Status = "Reconnected — waiting for vnavmesh";
            nextResumeAttemptUtc = now.AddSeconds(3);
            return false;
        }

        if (!combatPlugins.TryEnableForLoop(out var activationMessage))
        {
            Status = $"Reconnected — waiting for BossMod autorotation / AI: {activationMessage}";
            nextResumeAttemptUtc = now.AddSeconds(3);
            if (lastResumeWarningUtc == DateTime.MinValue || now - lastResumeWarningUtc >= TimeSpan.FromSeconds(15))
            {
                log.Warning("Automatic resume is waiting for combat plugin integrations: {Reason}", activationMessage);
                lastResumeWarningUtc = now;
            }
            return false;
        }

        var contentsFinder = ContentsFinder.Instance();
        var queueState = contentsFinder == null ? ContentsFinderQueueState.None : contentsFinder->QueueInfo.QueueState;
        var inDuty = condition[ConditionFlag.BoundByDuty] || queueState == ContentsFinderQueueState.InContent;

        if (wasInDuty && !inDuty)
        {
            // Do not count a disconnected/abandoned duty as completed. The server may have removed the character from it.
            wasInDuty = false;
            vnav.RequestStop();
            ResetVnavApproachState();
            rewardScreenSeen = false;
            dutyCompletionReported = false;
            leaveDutyRequested = false;
            leaveDutyAtUtc = DateTime.MinValue;
            commendation.ResetDuty();
            requeueAtUtc = now.AddSeconds(RequeueDelaySeconds);
            lastQueueRequestUtc = DateTime.MinValue;
            confirmClickedForCurrentPop = false;
            Status = $"Reconnected — previous duty was not restored; re-queueing in {RequeueDelaySeconds}s";
            log.Warning("The previous duty was not active after reconnect. It was not counted as completed; the queue loop will continue.");
        }
        else if (!wasInDuty && inDuty)
        {
            // The character reappeared inside a duty. Adopt the state without sending a duplicate entry greeting.
            wasInDuty = true;
            ResetVnavApproachState();
            rewardScreenSeen = false;
            dutyCompletionReported = false;
            leaveDutyRequested = false;
            leaveDutyAtUtc = DateTime.MinValue;
            commendation.ResetDuty();
            Status = "Reconnected inside a duty — resuming";
            log.Information("The character reconnected inside a duty; the plugin adopted the current duty state without sending a duplicate greeting.");
        }
        else if (!wasInDuty && !inDuty)
        {
            var queueStillActive = queueState is ContentsFinderQueueState.Pending or ContentsFinderQueueState.Queued or ContentsFinderQueueState.Accepted
                || condition[ConditionFlag.InDutyQueue];
            if (!queueStillActive)
            {
                lastQueueRequestUtc = DateTime.MinValue;
                requeueAtUtc = now.AddSeconds(3);
            }
            Status = "Reconnected — resuming the duty queue";
        }
        else
        {
            // Reacquire the Boss and restart VNAV navigation after reconnect.
            ResetVnavApproachState();
            Status = "Reconnected — resumed the active duty";
        }

        if (inDuty)
            BeginOpeningTankWaitIfNeeded();
        else
            RestoreOpeningAiAfterTankWait("reconnected outside a duty");

        resumeAfterLoginPending = false;
        nextResumeAttemptUtc = DateTime.MinValue;
        nextCombatPluginCheckUtc = now.AddSeconds(3);
        log.Information("Guildhest Looper resumed after reconnect. In duty: {InDuty}; queue state: {QueueState}.", inDuty, queueState);
        return true;
    }

    private static string NormalizeChatText(string value)
    {
        return (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
    }

    private void SendConfiguredPartyMessage(bool enabled, string message, string eventName)
    {
        if (!enabled)
            return;

        var normalized = NormalizeChatText(message);
        if (string.IsNullOrWhiteSpace(normalized))
            return;

        try
        {
            if (sendPartyMessage(normalized))
                log.Information("Sent configured party message for {EventName}.", eventName);
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to send configured party message for {EventName}.", eventName);
        }
    }

    private void ScheduleConfiguredPartyMessage(bool enabled, string message, string eventName)
    {
        if (!enabled || string.IsNullOrWhiteSpace(NormalizeChatText(message)))
            return;

        var delaySeconds = Random.Shared.Next(1, 4);
        var sendAt = DateTime.UtcNow.AddSeconds(delaySeconds);
        if (eventName == "duty-entry")
            entryMessageSendAtUtc = sendAt;
        else
            completionMessageSendAtUtc = sendAt;

        log.Information("Scheduled configured party message for {EventName} in {Delay}s.", eventName, delaySeconds);
    }

    private void UpdateScheduledPartyMessages(DateTime now)
    {
        if (entryMessageSendAtUtc != DateTime.MinValue && now >= entryMessageSendAtUtc)
        {
            entryMessageSendAtUtc = DateTime.MinValue;
            SendConfiguredPartyMessage(EntryMessageEnabled, EntryMessage, "duty-entry");
        }

        if (completionMessageSendAtUtc != DateTime.MinValue && now >= completionMessageSendAtUtc)
        {
            completionMessageSendAtUtc = DateTime.MinValue;
            ScheduleConfiguredPartyMessage(CompletionMessageEnabled, CompletionMessage, "duty-completion");
        }
    }

    private void StartPostDutyAutomation(DateTime now)
    {
        if (rewardScreenSeen)
            return;

        rewardScreenSeen = true;
        SendConfiguredPartyMessage(CompletionMessageEnabled, CompletionMessage, "duty-completion");
        leaveDutyAtUtc = AutoLeaveAfterDuty ? now.AddSeconds(ExitDelaySeconds) : DateTime.MinValue;
        log.Information("Duty completion detected. Auto-leave: {Enabled}; delay: {Delay}s.", AutoLeaveAfterDuty, ExitDelaySeconds);
    }

    public unsafe void Update()
    {
        var now = DateTime.UtcNow;
        vnav.Tick();

        if (!clientState.IsLoggedIn)
        {
            if (Enabled && !waitingForLogin)
                OnClientLogout(0, 0);
            return;
        }

        // Fallback for a missed Login notification: only resume after the actual character data is ready.
        if (waitingForLogin)
        {
            var loginPlayerState = PlayerState.Instance();
            if (objectTable.LocalPlayer != null && loginPlayerState != null &&
                loginPlayerState->IsLoaded && loginPlayerState->ContentId != 0)
            {
                OnClientLogin();
            }
        }

        if (resumeAfterLoginPending && !TryResumeAfterLogin(now))
            return;

        UpdateCharacterStatistics();
        if (!Enabled)
        {
            if (now >= nextCombatPluginCheckUtc)
            {
                combatPlugins.RefreshStatus();
                nextCombatPluginCheckUtc = now.AddSeconds(3);
            }
            return;
        }

        UpdateScheduledPartyMessages(now);

        var betweenAreas = condition[ConditionFlag.BetweenAreas];
        var boundByDuty = condition[ConditionFlag.BoundByDuty];
        var contentsFinder = ContentsFinder.Instance();
        var queueState = contentsFinder == null ? ContentsFinderQueueState.None : contentsFinder->QueueInfo.QueueState;

        if (betweenAreas)
        {
            Status = "Loading area...";
            return;
        }

        var inDuty = boundByDuty || queueState == ContentsFinderQueueState.InContent;
        if (inDuty)
        {
            if (!wasInDuty)
            {
                wasInDuty = true;
                ResetVnavApproachState();
                confirmClickedForCurrentPop = false;
                lastQueueRequestUtc = DateTime.MinValue;
                lastLeaveAttemptUtc = DateTime.MinValue;
                rewardScreenSeen = false;
                dutyCompletionReported = false;
                leaveDutyRequested = false;
                leaveDutyAtUtc = DateTime.MinValue;
                commendation.ResetDuty();
                Status = "Duty in progress";
                BeginOpeningTankWaitIfNeeded();
                ScheduleConfiguredPartyMessage(EntryMessageEnabled, EntryMessage, "duty-entry");
                log.Information("Entered duty; VNAV boss approach will start when the Boss and navmesh are ready.");
            }

            if (now >= nextCombatPluginCheckUtc)
            {
                if (!combatPlugins.EnsureLoopModes(out var reason))
                {
                    SetEnabled(false);
                    Status = "Stopped: a required combat plugin or AI mode could not be activated";
                    log.Warning("Guildhest Looper stopped because a required combat plugin or AI mode became unavailable: {Reason}", reason);
                    combatPlugins.ReportActivationFailure(reason);
                    return;
                }
                nextCombatPluginCheckUtc = now.AddSeconds(3);
            }

            var boss = UpdateBossTargetLock();
            UpdateVnavBossApproach(now, boss);
            UpdatePostDutyAutomation(now);
            return;
        }

        if (now >= nextCombatPluginCheckUtc)
        {
            if (!combatPlugins.EnsureLoopModes(out var reason))
            {
                SetEnabled(false);
                Status = "Stopped: a required combat plugin or AI mode could not be activated";
                log.Warning("Guildhest Looper stopped because a required combat plugin or AI mode became unavailable: {Reason}", reason);
                combatPlugins.ReportActivationFailure(reason);
                return;
            }
            nextCombatPluginCheckUtc = now.AddSeconds(3);
        }

        if (wasInDuty)
        {
            wasInDuty = false;
            lastForcedBossTargetId = 0;
            StopVnavBossApproach();
            RestoreOpeningAiAfterTankWait("duty ended");
            if (currentCharacterStatistics != null)
            {
                currentCharacterStatistics.CompletedRuns++;
                saveStatistics();
            }
            rewardScreenSeen = false;
            dutyCompletionReported = false;
            leaveDutyRequested = false;
            leaveDutyAtUtc = DateTime.MinValue;
            commendation.ResetDuty();
            requeueAtUtc = now.AddSeconds(RequeueDelaySeconds);
            lastQueueRequestUtc = DateTime.MinValue;
            confirmClickedForCurrentPop = false;
            Status = $"Duty completed. Re-queueing in {RequeueDelaySeconds}s";
            log.Information("Duty ended. Completed runs: {CompletedRuns}. Recorded commendations: {TotalCommendations}. Requeue delay: {Delay}s.", CompletedRuns, TotalCommendations, RequeueDelaySeconds);
            return;
        }

        if (queueState == ContentsFinderQueueState.Ready || condition[ConditionFlag.WaitingForDutyFinder])
        {
            if (AutoAcceptDutyPop)
            {
                Status = "Duty matched; waiting to accept";
                TryAcceptDutyPop(now);
            }
            else
            {
                Status = "Duty matched; please accept manually";
            }
            return;
        }

        if (queueState is ContentsFinderQueueState.Pending or ContentsFinderQueueState.Queued or ContentsFinderQueueState.Accepted || condition[ConditionFlag.InDutyQueue])
        {
            confirmClickedForCurrentPop = false;
            Status = queueState == ContentsFinderQueueState.Accepted ? "Accepted; waiting to enter duty" : "In queue...";
            lastQueueRequestUtc = DateTime.MinValue;
            return;
        }

        if (requeueAtUtc > now)
        {
            var remain = Math.Max(0, (int)Math.Ceiling((requeueAtUtc - now).TotalSeconds));
            Status = $"Re-queueing in {remain}s";
            return;
        }

        if (lastQueueRequestUtc != DateTime.MinValue && now - lastQueueRequestUtc < TimeSpan.FromSeconds(20))
        {
            Status = "Queue request sent; waiting for the game...";
            return;
        }

        QueueUnderTheArmor(now);
    }

    private unsafe void UpdateCharacterStatistics()
    {
        var playerState = PlayerState.Instance();
        if (playerState == null || !playerState->IsLoaded || playerState->ContentId == 0)
            return;

        var contentId = playerState->ContentId;
        var key = contentId.ToString("X16");
        var currentCount = Math.Max(0, (int)playerState->PlayerCommendations);

        if (!configuration.Characters.TryGetValue(key, out var statistics))
        {
            statistics = new CharacterStatistics
            {
                LastKnownPlayerCommendations = currentCount,
                HasCommendationBaseline = true,
            };
            configuration.Characters[key] = statistics;
            currentCharacterStatistics = statistics;
            currentContentId = contentId;
            saveStatistics();
            log.Information("Initialized statistics for character {ContentId}; baseline: {Count}.", key, currentCount);
            return;
        }

        currentCharacterStatistics = statistics;
        if (currentContentId != contentId)
            currentContentId = contentId;

        if (!statistics.HasCommendationBaseline)
        {
            statistics.LastKnownPlayerCommendations = currentCount;
            statistics.HasCommendationBaseline = true;
            saveStatistics();
            return;
        }

        if (currentCount > statistics.LastKnownPlayerCommendations)
        {
            var gained = currentCount - statistics.LastKnownPlayerCommendations;
            if (Enabled && wasInDuty)
            {
                statistics.TotalCommendations += gained;
                log.Information("Recorded {Gained} commendation(s) earned during a Guildhest Looper duty. Plugin total: {Total}.", gained, statistics.TotalCommendations);
            }

            statistics.LastKnownPlayerCommendations = currentCount;
            saveStatistics();
        }
        else if (currentCount < statistics.LastKnownPlayerCommendations)
        {
            var previousCount = statistics.LastKnownPlayerCommendations;
            statistics.LastKnownPlayerCommendations = currentCount;
            saveStatistics();
            log.Warning("Player commendation baseline reset from {Previous} to {Current}.", previousCount, currentCount);
        }
    }

    private IBattleNpc? UpdateBossTargetLock()
    {
        var boss = objectTable
            .OfType<IBattleNpc>()
            .Where(npc =>
                npc.IsTargetable &&
                !npc.IsDead &&
                npc.MaxHp > 0 &&
                npc.BattleNpcKind is not (
                    BattleNpcSubKind.BNpcPart or
                    BattleNpcSubKind.Pet or
                    BattleNpcSubKind.Buddy or
                    BattleNpcSubKind.Player or
                    BattleNpcSubKind.RaceChocobo or
                    BattleNpcSubKind.LovmMinion or
                    BattleNpcSubKind.NpcPartyMember))
            .OrderByDescending(npc => npc.MaxHp)
            .ThenBy(npc => npc.CurrentDistance)
            .FirstOrDefault();

        if (boss == null)
        {
            lastForcedBossTargetId = 0;
            return null;
        }

        var bossId = boss.GameObjectId;

        // Do not acquire or retain a Boss target while a non-tank is waiting
        // for the party tank to begin the opening pull.
        if (waitingForTankDeparture)
        {
            if (targetManager.Target?.GameObjectId == bossId)
                targetManager.Target = null;

            lastForcedBossTargetId = 0;
            return boss;
        }

        if (targetManager.Target?.GameObjectId == bossId)
        {
            lastForcedBossTargetId = bossId;
            return boss;
        }

        targetManager.Target = boss;
        if (lastForcedBossTargetId != bossId)
            log.Information("Boss target lock acquired: {Name} (max HP: {MaxHp}, object ID: {ObjectId}).",
                boss.Name.TextValue, boss.MaxHp, bossId);

        lastForcedBossTargetId = bossId;
        return boss;
    }

    private void BeginOpeningTankWaitIfNeeded()
    {
        var player = objectTable.LocalPlayer;
        if (!VnavBossApproachEnabled || player == null || player.ClassJob.Value.Role == 1)
            return;
        if (waitingForTankDeparture)
            return;

        openingTankTrackingArmed = false;

        // Prevent BossMod from moving before the party tank starts the opening pull.
        var movementSuppressed = combatPlugins.SetVnavMovementSuppressed(true, out var movementMessage);
        var aiPaused = combatPlugins.SetOpeningAiPaused(true, out var aiMessage);
        openingAiPausedForTankDeparture = aiPaused;
        waitingForTankDeparture = movementSuppressed || aiPaused;

        if (waitingForTankDeparture)
        {
            Status = aiPaused
                ? "Waiting for the opening barrier; BossMod global AI is paused"
                : "Waiting for the opening barrier; BossMod movement is suppressed";
            log.Information(
                "Non-tank opening wait started. BossMod AI paused: {AiPaused}; movement suppressed: {MovementSuppressed}.",
                aiPaused,
                movementSuppressed);
            if (!movementSuppressed)
                log.Warning("Could not suppress BossMod movement during the opening wait: {Reason}", movementMessage);
            if (!aiPaused)
                log.Warning("Could not disable BossMod global AI during the opening wait: {Reason}", aiMessage);
            return;
        }

        // If neither public control is available, do not wait while BossMod remains free to move.
        openingTankDeparted = true;
        Status = "Could not pause BossMod opening movement; using the regular approach";
        log.Warning(
            "Could not pause BossMod AI or suppress movement for the opening wait. Falling back to the regular approach. AI: {AiReason}; movement: {MovementReason}",
            aiMessage,
            movementMessage);
    }

    private bool ReleaseOpeningTankWait(string reason)
    {
        if (!waitingForTankDeparture)
            return true;

        // Keep BossMod movement blocked before re-enabling AI and handing movement to VNAV.
        if (!combatPlugins.SetVnavMovementSuppressed(true, out var movementMessage))
        {
            Status = $"Waiting for the party tank; could not reserve movement for VNAV: {movementMessage}";
            log.Warning("Could not prepare BossMod movement suppression for VNAV after {Reason}: {Error}", reason, movementMessage);
            return false;
        }

        if (openingAiPausedForTankDeparture &&
            !combatPlugins.SetOpeningAiPaused(false, out var aiMessage))
        {
            Status = $"Waiting for the party tank; BossMod AI could not be resumed: {aiMessage}";
            log.Warning("BossMod global AI could not be resumed after {Reason}: {Error}", reason, aiMessage);
            return false;
        }

        openingAiPausedForTankDeparture = false;
        waitingForTankDeparture = false;
        log.Information("Released the non-tank opening wait after {Reason}. BossMod movement remains suppressed for the VNAV handoff.", reason);
        return true;
    }

    private void RestoreOpeningAiAfterTankWait(string reason)
    {
        if (!waitingForTankDeparture && !openingAiPausedForTankDeparture)
            return;

        if (openingAiPausedForTankDeparture &&
            !combatPlugins.SetOpeningAiPaused(false, out var message))
        {
            log.Warning("Could not restore BossMod global AI after {Reason}: {Error}", reason, message);
            return;
        }

        waitingForTankDeparture = false;
        openingAiPausedForTankDeparture = false;
        log.Information("Restored BossMod global AI after {Reason}.", reason);
    }

    private bool ShouldStartVnavApproach(DateTime now, IBattleNpc? boss, IPlayerCharacter player)
    {
        // Tanks lead the opening approach. Non-tanks first wait for the opening
        // barrier to clear, then start tracking the tank's movement from a clean baseline.
        if (player.ClassJob.Value.Role == 1 || openingTankDeparted)
            return true;

        var partyTank = objectTable
            .OfType<IPlayerCharacter>()
            .Where(member => member.GameObjectId != player.GameObjectId && member.ClassJob.Value.Role == 1)
            .OrderBy(member => Vector3.DistanceSquared(member.Position, player.Position))
            .FirstOrDefault();

        if (partyTank == null)
        {
            // Do not use an elapsed-time fallback here: if the tank object is late to
            // load, allowing movement after a timeout could cross the opening barrier.
            Status = "Waiting for the party tank to appear";
            return false;
        }

        if (!openingTankTrackingArmed)
        {
            // A reliable in-game signal that the opening barrier has cleared:
            // the party tank has entered combat, or the Boss is already targeting it.
            // This avoids using movement accumulated while players are still behind the barrier.
            var tankHasEngaged = partyTank.StatusFlags.HasFlag(StatusFlags.InCombat) ||
                                 (boss != null && boss.TargetObjectId == partyTank.GameObjectId);
            if (!tankHasEngaged)
            {
                Status = "Waiting for the opening barrier to clear before tracking the party tank";
                return false;
            }

            openingTankTrackingArmed = true;
            openingTankObjectId = partyTank.GameObjectId;
            openingTankInitialPosition = partyTank.Position;
            openingTankInitialPositionCaptured = true;
            log.Information(
                "Opening barrier clear confirmed by party tank engagement. Started tracking tank {Name} from position ({X:F2}, {Y:F2}, {Z:F2}).",
                partyTank.Name.TextValue,
                partyTank.Position.X,
                partyTank.Position.Y,
                partyTank.Position.Z);
            Status = "Opening barrier cleared; tracking party tank movement";
            return false;
        }

        if (!openingTankInitialPositionCaptured || openingTankObjectId != partyTank.GameObjectId)
        {
            openingTankObjectId = partyTank.GameObjectId;
            openingTankInitialPosition = partyTank.Position;
            openingTankInitialPositionCaptured = true;
            log.Information("Reacquired party tank {Name} for the opening approach after the barrier was cleared.", partyTank.Name.TextValue);
        }

        var tankDisplacement = Vector3.Distance(partyTank.Position, openingTankInitialPosition);
        var tankHasAdvanced = false;
        if (boss != null)
        {
            var tankBossDistance = Vector3.Distance(partyTank.Position, boss.Position);
            var playerBossDistance = Vector3.Distance(player.Position, boss.Position);
            tankHasAdvanced =
                tankDisplacement >= 1.25f ||
                tankBossDistance + 1.5f < playerBossDistance ||
                tankBossDistance <= boss.HitboxRadius + 6f;
        }
        else
        {
            tankHasAdvanced = tankDisplacement >= 1.25f;
        }

        if (!tankHasAdvanced)
        {
            Status = "Waiting for the party tank to start moving";
            return false;
        }

        if (!ReleaseOpeningTankWait("party tank departure detected"))
            return false;

        openingTankDeparted = true;
        Status = "Party tank started moving; beginning Boss approach";
        log.Information(
            "Party tank {Name} has started moving ({Displacement:F1}y from the initial position); restoring BossMod AI and releasing the non-tank VNAV approach.",
            partyTank.Name.TextValue,
            tankDisplacement);
        return true;
    }

    private Vector3 CalculateTankOpeningDestination(IBattleNpc boss, IPlayerCharacter player)
    {
        // Extend the tank's opening-position vector through the Boss to the far side from the party.
        // Use the position captured at duty entry so the route remains correct even if the Boss only
        // becomes targetable after the tank has already started moving.
        var tankStartPosition = tankOpeningStartPositionCaptured ? tankOpeningStartPosition : player.Position;
        var direction = boss.Position - tankStartPosition;
        direction.Y = 0;

        if (direction.LengthSquared() < 0.01f)
        {
            var fallbackPartyMember = objectTable
                .OfType<IPlayerCharacter>()
                .FirstOrDefault(member => member.GameObjectId != player.GameObjectId);

            if (fallbackPartyMember != null)
            {
                direction = boss.Position - fallbackPartyMember.Position;
                direction.Y = 0;
            }
        }

        if (direction.LengthSquared() < 0.01f)
            direction = Vector3.UnitZ;

        direction = Vector3.Normalize(direction);
        var offset = boss.HitboxRadius + player.HitboxRadius + 2.0f;
        return new Vector3(
            boss.Position.X + direction.X * offset,
            boss.Position.Y,
            boss.Position.Z + direction.Z * offset);
    }

    private void UpdateVnavBossApproach(DateTime now, IBattleNpc? boss)
    {
        if (!VnavBossApproachEnabled)
        {
            if (vnav.IsOwnedMovement || vnavApproachTargetId != 0)
                StopVnavBossApproach();
            RestoreOpeningAiAfterTankWait("VNAV Boss approach is disabled");
            return;
        }

        var player = objectTable.LocalPlayer;
        if (player == null)
        {
            Status = "VNAV waiting for local player data";
            return;
        }

        if (!ShouldStartVnavApproach(now, boss, player))
            return;

        if (boss == null)
        {
            if (vnav.IsOwnedMovement || vnavApproachTargetId != 0)
                StopVnavBossApproach(resetDutyOpeningState: false);
            Status = "Duty in progress; waiting for a valid Boss target";
            return;
        }

        var bossId = boss.GameObjectId;
        if (vnavApproachTargetId != bossId)
        {
            if (vnav.IsOwnedMovement)
            {
                vnav.RequestStop();
                if (vnav.IsOwnedMovement)
                {
                    Status = "VNAV is stopping the previous route before switching Boss targets";
                    return;
                }
            }

            // Keep BossMod movement blocked while VNAV takes ownership of the approach.
            // Releasing it here creates a frame where BossMod can walk directly at the target.
            vnavApproachTargetId = bossId;
            vnavApproachCompleted = false;
            vnavNextAttemptUtc = now;
            vnavMoveStartedAtUtc = DateTime.MinValue;

            vnavTankOpeningApproach = player.ClassJob.Value.Role == 1 && !vnavTankOpeningApproachCompleted;
            if (vnavTankOpeningApproach)
            {
                vnavApproachDestination = CalculateTankOpeningDestination(boss, player);
                vnavApproachDestinationRange = 0.8f;
                log.Information(
                    "Tank opening route selected. Moving to the far side of Boss {Name}; destination: {X:F2}, {Y:F2}, {Z:F2}.",
                    boss.Name.TextValue,
                    vnavApproachDestination.X,
                    vnavApproachDestination.Y,
                    vnavApproachDestination.Z);
            }
            else
            {
                vnavApproachDestination = boss.Position;
                vnavApproachDestinationRange = Math.Clamp(boss.HitboxRadius + player.HitboxRadius + 1.25f, 3f, 8f);
                log.Information("VNAV boss approach target changed to {Name} (object ID: {ObjectId}).", boss.Name.TextValue, bossId);
            }
        }

        var normalStopRange = Math.Clamp(boss.HitboxRadius + player.HitboxRadius + 1.25f, 3f, 8f);
        var stopRange = vnavTankOpeningApproach ? vnavApproachDestinationRange : normalStopRange;
        var destination = vnavTankOpeningApproach ? vnavApproachDestination : boss.Position;
        var distance = Vector3.Distance(player.Position, destination);
        var arrivalTolerance = vnavTankOpeningApproach ? 0.35f : 0.75f;

        if (vnavTankOpeningApproachCompleted)
        {
            Status = "Tank opening position established — BossMod AI controls combat movement";
            return;
        }

        if (distance <= stopRange + arrivalTolerance)
        {
            if (vnav.IsOwnedMovement)
            {
                vnav.RequestStop();
                if (vnav.IsOwnedMovement)
                {
                    Status = vnavTankOpeningApproach
                        ? "VNAV is stopping at the tank opening position"
                        : "VNAV is stopping at the Boss approach range";
                    return;
                }
            }

            vnavApproachCompleted = true;
            if (vnavTankOpeningApproach)
                vnavTankOpeningApproachCompleted = true;

            if (!combatPlugins.SetVnavMovementSuppressed(false, out var resumeMovementMessage))
            {
                Status = $"At Boss range, but BossMod movement could not be restored: {resumeMovementMessage}";
                return;
            }

            Status = vnavTankOpeningApproach
                ? "Tank opening position established — BossMod AI controls combat movement"
                : "At Boss approach range — BossMod AI controls combat movement";
            return;
        }

        if (vnavApproachCompleted && distance > stopRange + 2f)
            vnavApproachCompleted = false;
        if (vnavApproachCompleted)
            return;

        if (vnav.IsOwnedMovement && vnav.IsMoving)
        {
            Status = vnavTankOpeningApproach
                ? $"VNAV positioning beyond Boss ({distance:F1}y away)"
                : $"VNAV pathfinding to Boss ({distance:F1}y away)";
            return;
        }

        if (vnav.IsOwnedMovement && !vnav.IsMoving)
        {
            if (vnavMoveStartedAtUtc != DateTime.MinValue && now - vnavMoveStartedAtUtc < TimeSpan.FromSeconds(2))
            {
                Status = "VNAV is preparing the Boss route...";
                return;
            }

            vnav.ForgetOwnedMovement();
            combatPlugins.SetVnavMovementSuppressed(false, out _);
            vnavNextAttemptUtc = now.AddSeconds(2);
            log.Warning("VNAV route ended before reaching its destination; another path request will be attempted.");
        }

        if (vnav.IsMoving)
        {
            Status = "VNAV is busy with another route; waiting before approaching the Boss";
            return;
        }

        if (now < vnavNextAttemptUtc)
            return;

        if (!vnav.IsNavmeshReady)
        {
            Status = "Waiting for VNAV navmesh to load for this duty";
            vnavNextAttemptUtc = now.AddSeconds(1);
            return;
        }

        if (!combatPlugins.SetVnavMovementSuppressed(true, out var suppressMessage))
        {
            Status = $"Could not hand movement to VNAV: {suppressMessage}";
            log.Warning("VNAV boss approach blocked because BossMod movement could not be suppressed: {Reason}", suppressMessage);
            vnavNextAttemptUtc = now.AddSeconds(3);
            return;
        }

        if (vnav.TryMoveCloseTo(destination, stopRange, out var moveMessage))
        {
            vnavMoveStartedAtUtc = now;
            Status = vnavTankOpeningApproach
                ? $"VNAV positioning beyond Boss ({distance:F1}y away)"
                : $"VNAV navigating to Boss ({distance:F1}y away)";
            log.Information(
                "Started VNAV {ApproachMode} for Boss {Name}; stop range: {Range:F1}y.",
                vnavTankOpeningApproach ? "tank far-side opening route" : "approach",
                boss.Name.TextValue,
                stopRange);
        }
        else
        {
            combatPlugins.SetVnavMovementSuppressed(false, out _);
            Status = $"VNAV could not start Boss pathfinding: {moveMessage}";
            log.Warning("VNAV could not start Boss approach: {Reason}", moveMessage);
            vnavNextAttemptUtc = now.AddSeconds(3);
        }
    }

    private void StopVnavBossApproach(bool resetDutyOpeningState = true)
    {
        if (vnav.IsOwnedMovement)
            vnav.RequestStop();

        combatPlugins.SetVnavMovementSuppressed(false, out _);
        if (resetDutyOpeningState)
        {
            ResetVnavApproachState();
            return;
        }

        // A temporarily unavailable Boss must not erase the tank-departure signal or
        // make the one-time tank opening position run again in the same duty.
        vnavApproachTargetId = 0;
        vnavApproachCompleted = false;
        vnavNextAttemptUtc = DateTime.MinValue;
        vnavMoveStartedAtUtc = DateTime.MinValue;
        vnavTankOpeningApproach = false;
        vnavApproachDestination = Vector3.Zero;
        vnavApproachDestinationRange = 0f;
    }

    private void ResetVnavApproachState()
    {
        vnavApproachTargetId = 0;
        vnavApproachCompleted = false;
        vnavNextAttemptUtc = DateTime.MinValue;
        vnavMoveStartedAtUtc = DateTime.MinValue;
        vnavTankOpeningApproach = false;
        vnavTankOpeningApproachCompleted = false;
        vnavApproachDestination = Vector3.Zero;
        vnavApproachDestinationRange = 0f;
        openingTankObjectId = 0;
        openingTankInitialPosition = Vector3.Zero;
        openingTankInitialPositionCaptured = false;
        openingTankTrackingArmed = false;
        openingTankDeparted = false;

        var localPlayer = objectTable.LocalPlayer;
        tankOpeningStartPositionCaptured = localPlayer?.ClassJob.Value.Role == 1;
        tankOpeningStartPosition = tankOpeningStartPositionCaptured && localPlayer != null
            ? localPlayer.Position
            : Vector3.Zero;
    }

    private unsafe void UpdatePostDutyAutomation(DateTime now)
    {
        var candidatesAvailable = commendation.HasCandidates;
        if (!rewardScreenSeen && (dutyCompletionReported || candidatesAvailable))
            StartPostDutyAutomation(now);

        if (AutoCommendationEnabled && !commendation.VotedThisDuty && (rewardScreenSeen || candidatesAvailable))
        {
            if (commendation.TryVote(PreferredCommendationTargets, out var voteMessage))
                log.Information("Auto-commendation confirmed: {Message}.", voteMessage);
            else if (!string.IsNullOrEmpty(voteMessage))
                Status = voteMessage;
        }

        if (!rewardScreenSeen)
        {
            Status = "Duty in progress; waiting for completion or commendation candidates";
            return;
        }

        if (!AutoLeaveAfterDuty || leaveDutyRequested || leaveDutyAtUtc == DateTime.MinValue)
        {
            if (!AutoLeaveAfterDuty)
                Status = commendation.VotedThisDuty ? "Commendation given; waiting for manual exit" : "Duty results: waiting for commendation or manual exit";
            return;
        }

        if (now < leaveDutyAtUtc)
        {
            var remain = Math.Max(0, (int)Math.Ceiling((leaveDutyAtUtc - now).TotalSeconds));
            Status = AutoCommendationEnabled && !commendation.VotedThisDuty
                ? $"Duty results: waiting for commendation; leaving in {remain}s"
                : $"Duty results: leaving in {remain}s";
            return;
        }

        if (condition[ConditionFlag.InCombat])
        {
            Status = "Leave timer elapsed; waiting to leave combat";
            return;
        }

        if (now - lastLeaveAttemptUtc < TimeSpan.FromSeconds(2))
            return;

        lastLeaveAttemptUtc = now;
        if (nativeDutyExit.TryLeave(out var leaveMessage))
        {
            leaveDutyRequested = true;
            Status = "Leave-duty command sent";
            log.Information("Auto-leave command accepted after {Delay}s.", ExitDelaySeconds);
        }
        else
        {
            Status = $"Auto-leave failed: {leaveMessage}";
            log.Warning("Auto-leave failed: {Message}.", leaveMessage);
        }
    }

    private unsafe void QueueUnderTheArmor(DateTime now)
    {
        if (!combatPlugins.EnsureLoopModes(out var combatMessage))
        {
            log.Warning("Duty queue blocked because BossMod autorotation or AI could not be activated: {Reason}", combatMessage);
            SetEnabled(false);
            combatPlugins.ReportActivationFailure(combatMessage);
            Status = "Stopped: BossMod autorotation or AI could not be activated";
            return;
        }

        var contentsFinder = ContentsFinder.Instance();
        if (contentsFinder == null)
        {
            Status = "Unable to queue: ContentsFinder is not ready";
            lastQueueRequestUtc = now;
            return;
        }

        contentsFinder->IsUnrestrictedParty = false;
        contentsFinder->IsExplorerMode = false;
        uint conditionId = UnderTheArmorConditionId;
        contentsFinder->QueueInfo.QueueDuties(&conditionId, 1, 0);
        lastQueueRequestUtc = now;
        Status = "Duty Finder queue request sent for Under the Armor";
        log.Information("Queued ContentFinderCondition {ConditionId} through Duty Finder.", UnderTheArmorConditionId);
    }

    private unsafe void TryAcceptDutyPop(DateTime now)
    {
        if (confirmClickedForCurrentPop || now - lastConfirmAttemptUtc < TimeSpan.FromMilliseconds(750))
            return;

        lastConfirmAttemptUtc = now;
        var addon = gameGui.GetAddonByName<AddonContentsFinderConfirm>("ContentsFinderConfirm", 1);
        if (addon == null || !addon->IsReady || !addon->IsVisible || addon->CommenceButton == null)
            return;

        var button = addon->CommenceButton;
        if (!button->IsEnabled || button->AtkComponentBase.OwnerNode == null)
            return;

        if (!ClickCommenceButton(addon, button))
            return;

        confirmClickedForCurrentPop = true;
        Status = "Commence button clicked";
        log.Information("Clicked Duty Finder Commence once.");
    }

    private static unsafe bool ClickCommenceButton(AddonContentsFinderConfirm* addon, AtkComponentButton* button)
    {
        var ownerNode = button->AtkComponentBase.OwnerNode;
        if (ownerNode == null)
            return false;

        var currentEvent = ownerNode->AtkResNode.AtkEventManager.Event;
        while (currentEvent != null)
        {
            if (currentEvent->State.EventType == AtkEventType.ButtonClick)
            {
                ((AtkUnitBase*)addon)->ReceiveEvent(
                    currentEvent->State.EventType,
                    (int)currentEvent->Param,
                    currentEvent,
                    null);
                return true;
            }

            currentEvent = currentEvent->NextEvent;
        }

        return false;
    }
}

internal sealed unsafe class AutoCommendation
{
    private const int MaxCandidates = 7;
    private const string VoteSignature = "48 89 5C 24 ?? 57 48 83 EC 20 48 8B F9 E8 ?? ?? ?? ?? 48 8B C8 E8 ?? ?? ?? ?? 48 8B D8 48 85 C0 74 ?? 48 8B C8";
    private const string GetCandidatesSignature = "48 89 5C 24 ?? 57 48 83 EC 20 8B DA 48 8B F9 E8 ?? ?? ?? ?? 48 8B C8 E8 ?? ?? ?? ?? 48 85 C0 75";
    private readonly IPartyList partyList;
    private readonly IObjectTable objectTable;
    private readonly IClientState clientState;
    private readonly IPluginLog log;
    private readonly Action<string> echoMessage;
    private delegate* unmanaged<ulong, byte> vote;
    private delegate* unmanaged<ulong*, uint, uint> getCandidates;
    private DateTime nextAttemptUtc = DateTime.MinValue;

    public bool VotedThisDuty { get; private set; }
    public bool HasCandidates => !VotedThisDuty && getCandidates != null && GetCandidateIds().Count > 0;
    public string Status { get; private set; } = "Waiting for duty results";

    public AutoCommendation(ISigScanner sigScanner, IPartyList partyList, IObjectTable objectTable, IClientState clientState, IPluginLog log, Action<string> echoMessage)
    {
        this.partyList = partyList;
        this.objectTable = objectTable;
        this.clientState = clientState;
        this.log = log;
        this.echoMessage = echoMessage;

        if (sigScanner.TryScanText(VoteSignature, out var voteAddress) &&
            sigScanner.TryScanText(GetCandidatesSignature, out var candidatesAddress))
        {
            vote = (delegate* unmanaged<ulong, byte>)voteAddress;
            getCandidates = (delegate* unmanaged<ulong*, uint, uint>)candidatesAddress;
            Status = "Auto-commendation is ready";
        }
        else
        {
            vote = null;
            getCandidates = null;
            Status = "Could not locate game commendation functions; auto-commendation disabled";
            log.Warning("Could not resolve commendation functions. Auto-commendation is disabled for safety.");
        }
    }

    public void ResetDuty()
    {
        VotedThisDuty = false;
        nextAttemptUtc = DateTime.MinValue;
        Status = "Waiting for duty results";
    }

    public bool TryVote(IReadOnlyList<string> preferredTargets, out string message)
    {
        message = string.Empty;
        if (VotedThisDuty)
        {
            message = Status;
            return true;
        }

        if (clientState.IsPvP)
        {
            Status = "Auto-commendation is disabled in PvP";
            message = Status;
            return false;
        }

        if (vote == null || getCandidates == null)
        {
            Status = "Commendation functions are unavailable; skipping";
            message = Status;
            return false;
        }

        var now = DateTime.UtcNow;
        if (now < nextAttemptUtc)
            return false;
        nextAttemptUtc = now.AddMilliseconds(500);

        var candidates = GetCandidateIds();
        if (candidates.Count == 0)
        {
            Status = "Waiting for eligible commendation candidates";
            message = Status;
            return false;
        }

        var playerState = PlayerState.Instance();
        var localContentId = playerState != null && playerState->IsLoaded
            ? playerState->ContentId
            : 0UL;

        var eligible = partyList.Where(member =>
                member.ContentId != 0 &&
                (localContentId == 0 || member.ContentId != localContentId) &&
                candidates.Contains(member.ContentId))
            .ToList();

        if (eligible.Count == 0)
        {
            Status = "No eligible party members found";
            message = Status;
            return false;
        }

        var selected = SelectTarget(eligible, preferredTargets, out var selectionReason);
        if (selected == null)
        {
            Status = "Could not find an eligible player";
            message = Status;
            return false;
        }

        vote(selected.ContentId);
        var remaining = GetCandidateIds();
        if (remaining.Count == 0)
        {
            VotedThisDuty = true;
            Status = $"Commendation given to: {selected.Name.TextValue}";
            message = $"{selected.Name.TextValue} ({selectionReason})";
            log.Information("Player commendation vote succeeded for {Name}, ContentId {ContentId}.", selected.Name.TextValue, selected.ContentId);
            try
            {
                echoMessage($"[Guildhest Looper] Commendation given to: {selected.Name.TextValue} | Content ID: {selected.ContentId}");
            }
            catch (Exception ex)
            {
                log.Error(ex, "Failed to print the commendation result to the Echo chat channel.");
            }
            return true;
        }

        Status = $"Tried to commend {selected.Name.TextValue}; waiting for game confirmation";
        message = Status;
        return false;
    }

    private List<ulong> GetCandidateIds()
    {
        var buffer = stackalloc ulong[MaxCandidates];
        var count = Math.Min(getCandidates(buffer, MaxCandidates), (uint)MaxCandidates);
        var result = new List<ulong>((int)count);
        for (var i = 0; i < count; i++)
        {
            var contentId = buffer[i];
            if (contentId != 0)
                result.Add(contentId);
        }
        return result;
    }

    private IPartyMember? SelectTarget(List<IPartyMember> candidates, IReadOnlyList<string> preferredTargets, out string reason)
    {
        for (var index = 0; index < preferredTargets.Count; index++)
        {
            var targetText = preferredTargets[index].Trim();
            if (targetText.Length == 0)
                continue;
            var exactTarget = FindPreferredTarget(candidates, targetText);
            if (exactTarget != null)
            {
                reason = $"Priority #{index + 1}";
                return exactTarget;
            }
        }

        var ownRole = objectTable.LocalPlayer?.ClassJob.Value.Role ?? 0;
        var desiredRole = ownRole switch
        {
            1 => 4,
            4 => 1,
            2 or 3 => 2,
            _ => 0,
        };

        if (desiredRole != 0)
        {
            var roleCandidates = candidates.Where(member => desiredRole switch
            {
                1 => member.ClassJob.Value.Role == 1,
                2 => member.ClassJob.Value.Role is 2 or 3,
                4 => member.ClassJob.Value.Role == 4,
                _ => false,
            }).ToList();

            if (roleCandidates.Count > 0)
            {
                reason = desiredRole switch
                {
                    1 => "Tank priority",
                    2 => "DPS priority",
                    4 => "Healer priority",
                    _ => "Role preference",
                };
                return roleCandidates[Random.Shared.Next(roleCandidates.Count)];
            }
        }

        reason = preferredTargets.Count > 0
            ? "No priority target eligible; using role fallback"
            : "No preferred role eligible; selecting another candidate";
        return candidates[Random.Shared.Next(candidates.Count)];
    }

    private static IPartyMember? FindPreferredTarget(List<IPartyMember> candidates, string targetText)
    {
        if (TryParseId(targetText, out var id))
        {
            return candidates.FirstOrDefault(member =>
                member.ContentId == id ||
                member.EntityId == id ||
                member.GameObject?.GameObjectId == id);
        }

        return candidates.FirstOrDefault(member =>
            string.Equals(member.Name.TextValue, targetText, StringComparison.OrdinalIgnoreCase));
    }

    private static bool TryParseId(string value, out ulong id)
    {
        if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.TryParse(value.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id);
        if (ulong.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
            return true;
        return ulong.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id);
    }
}

internal sealed unsafe class NativeDutyExit
{
    private const int LeaveDutyCommand = 819;
    private readonly IPluginLog log;

    public NativeDutyExit(IPluginLog log)
    {
        this.log = log;
    }

    public bool TryLeave(out string message)
    {
        if (GameMain.ExecuteCommand(LeaveDutyCommand))
        {
            message = "Leave-duty command sent";
            return true;
        }

        message = "The game rejected the leave command; retrying in 2s";
        log.Warning("GameMain.ExecuteCommand({Command}) returned false.", LeaveDutyCommand);
        return false;
    }
}





internal sealed partial class MainWindow : Window
{
    private static readonly Vector4 AccentColor = new(0.48f, 0.72f, 1.00f, 1f);
    private static readonly Vector4 GoodColor = new(0.35f, 0.86f, 0.52f, 1f);
    private static readonly Vector4 WarningColor = new(1.00f, 0.66f, 0.25f, 1f);
    private static readonly Vector4 MutedColor = new(0.62f, 0.66f, 0.73f, 1f);

    private readonly DutyLoopController controller;
    private readonly PluginConfiguration configuration;
    private readonly Action saveConfiguration;
    private List<string> preferredTargets;
    private string newPreferredTarget = string.Empty;
    private string entryMessage;
    private string completionMessage;

    public MainWindow(DutyLoopController controller, PluginConfiguration configuration, Action saveConfiguration) : base("Guildhest Looper")
    {
        this.controller = controller;
        this.configuration = configuration;
        this.saveConfiguration = saveConfiguration;
        preferredTargets = controller.PreferredCommendationTargets.ToList();
        entryMessage = controller.EntryMessage;
        completionMessage = controller.CompletionMessage;
        Size = new Vector2(860, 720);
        SizeCondition = ImGuiCond.FirstUseEver;
    }



    public override void Draw()
    {
        DrawLanguageSelector();
        if (configuration.Language == "zh-TW") DrawTraditionalChinese(); else DrawEnglish();
    }

    private void DrawEnglish()
    {
        DrawHeader();
        DrawRuntimePanel();
        DrawDependencyPanel();
        ImGui.Spacing();

        if (ImGui.BeginTabBar("##GuildhestLooperTabs"))
        {
            if (ImGui.BeginTabItem("Overview"))
            {
                DrawOverviewTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Automation"))
            {
                DrawAutomationTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Commendation"))
            {
                DrawCommendationTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Messages"))
            {
                DrawMessagesTab();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Statistics"))
            {
                DrawStatisticsTab();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

        ImGui.Separator();
        ImGui.TextDisabled("Guildhest Looper  •  /ghl  •  Settings are saved automatically per Dalamud profile.");
    }



    private void DrawHeader()
    {
        ImGui.TextColored(AccentColor, "GUILDHEST LOOPER");
        ImGui.SameLine();
        ImGui.TextDisabled($"v{typeof(Plugin).Assembly.GetName().Version?.ToString(3) ?? "?"}  |  TESTING");
        ImGui.SameLine();
        ImGui.TextDisabled("  •  AUTOMATION");
        ImGui.TextDisabled("UNDER THE ARMOR");
        ImGui.Separator();
    }

    private void DrawRuntimePanel()
    {
        ImGui.BeginChild("##RuntimePanel", new Vector2(0, 88), true);
        ImGui.TextDisabled("AUTOMATION");
        ImGui.SameLine();
        ImGui.TextColored(controller.Enabled ? GoodColor : MutedColor,
            controller.Enabled ? "RUNNING" : "STOPPED");
        ImGui.SameLine();
        ImGui.SetCursorPosX(Math.Max(ImGui.GetCursorPosX(), ImGui.GetWindowWidth() - 172));
        var buttonLabel = controller.Enabled ? "Stop loop" : "Start loop";
        if (ImGui.Button(buttonLabel, new Vector2(148, 28)))
            controller.SetEnabled(!controller.Enabled);
        ImGui.TextWrapped(controller.Status);
        ImGui.EndChild();
    }

    private void DrawDependencyPanel()
    {
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var cardWidth = Math.Max(120f, (ImGui.GetContentRegionAvail().X - spacing) / 2f);
        ImGui.BeginChild("##BossModCard", new Vector2(cardWidth, 152), true);
        ImGui.TextDisabled("COMBAT  /  BOSSMOD VBM");
        ImGui.TextColored(controller.BossModReady ? GoodColor : WarningColor,
            controller.BossModReady ? "READY" : "UNAVAILABLE");
        ImGui.TextWrapped(controller.BossModStatus);
        ImGui.EndChild();

        ImGui.SameLine();
        ImGui.BeginChild("##VnavCard", new Vector2(0, 152), true);
        ImGui.TextDisabled("NAVIGATION  /  VNAVMESH");
        ImGui.TextColored(!controller.VnavBossApproachEnabled || controller.VnavReady ? GoodColor : WarningColor,
            !controller.VnavBossApproachEnabled ? "OPTIONAL / OFF" : controller.VnavReady ? "READY" : "UNAVAILABLE");
        ImGui.TextWrapped(controller.VnavStatus);
        ImGui.EndChild();

        if (!string.IsNullOrWhiteSpace(controller.DependencyWarning))
        {
            ImGui.Spacing();
            ImGui.TextColored(WarningColor, "Dependency notice");
            ImGui.PushTextWrapPos();
            ImGui.TextWrapped(controller.DependencyWarning);
            ImGui.PopTextWrapPos();
            ImGui.TextDisabled(controller.DependenciesReady
                ? "The loop remains stopped. Resolve the warning, then enable it again."
                : "Install, enable, and load the original BossMod/VBM plugin with VBM Default and VBM AI presets.");
        }
    }

    private static void DrawSection(string title, string description)
    {
        ImGui.TextColored(AccentColor, title);
        ImGui.TextDisabled(description);
        ImGui.Separator();
    }

    private void DrawOverviewTab()
    {
        ImGui.Spacing();
        DrawSection("At a glance", "Current automation state and the next queue cycle.");

        DrawInfoRow("Duty", "Under the Armor");
        DrawInfoRow("Queue method", "Standard Duty Finder");
        DrawInfoRow("Re-queue delay", $"{controller.RequeueDelaySeconds} seconds");

        ImGui.Spacing();
        DrawSection("Quick status", "The loop requires BossMod VBM autorotation and AI to be ready.");
        ImGui.BulletText($"BossMod VBM: {controller.BossModStatus}");
        ImGui.BulletText($"VNAV: {controller.VnavStatus}");

        if (!controller.DependenciesReady)
            ImGui.TextColored(WarningColor, "BossMod combat integration is not ready.");
        else
            ImGui.TextColored(GoodColor, "BossMod autorotation and AI ready.");
    }

    private static void DrawInfoRow(string label, string value)
    {
        ImGui.TextDisabled(label);
        ImGui.SameLine(190);
        ImGui.Text(value);
    }

    private void DrawAutomationTab()
    {
        ImGui.Spacing();
        DrawSection("Duty cycle", "Control how the plugin accepts, enters, and repeats duties.");

        var enabled = controller.AutoAcceptDutyPop;
        if (ImGui.Checkbox("Automatically accept the Duty Finder popup", ref enabled))
            controller.AutoAcceptDutyPop = enabled;

        ImGui.Spacing();
        var requeueDelay = controller.RequeueDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Re-queue delay after leaving duty (seconds)", ref requeueDelay))
            controller.RequeueDelaySeconds = requeueDelay;
        ImGui.TextDisabled("Default: 1 second. Minimum: 1 second. Maximum: 120 seconds.");

        ImGui.Spacing();
        DrawSection("Boss approach (VNAV)", "Non-tanks wait for the party tank to move first. Tanks take a one-time route to the far side of the Boss, then BossMod AI resumes combat movement.");

        var vnavApproach = controller.VnavBossApproachEnabled;
        if (ImGui.Checkbox("Use VNAV to approach the Boss after entering a duty", ref vnavApproach))
            controller.VnavBossApproachEnabled = vnavApproach;
        ImGui.TextDisabled("Stops outside the Boss and player hitboxes. Native forward Auto-run is not used.");

        ImGui.Spacing();
        DrawSection("Duty exit", "Optionally leave after the duty completion screen is detected.");

        var autoLeave = controller.AutoLeaveAfterDuty;
        if (ImGui.Checkbox("Automatically leave after duty completion", ref autoLeave))
            controller.AutoLeaveAfterDuty = autoLeave;

        var exitDelay = controller.ExitDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Leave delay (seconds)", ref exitDelay))
            controller.ExitDelaySeconds = exitDelay;
        ImGui.TextDisabled("The countdown begins when duty completion is detected.");
    }

    private void DrawCommendationTab()
    {
        ImGui.Spacing();
        DrawSection("Automatic commendation", "Choose a preferred party member or let role-based fallback select an eligible player.");

        var autoCommendation = controller.AutoCommendationEnabled;
        if (ImGui.Checkbox("Automatically commend a party member", ref autoCommendation))
            controller.AutoCommendationEnabled = autoCommendation;

        ImGui.Spacing();
        ImGui.Text("Priority list (top to bottom)");
        ImGui.TextDisabled("The first eligible player in this list receives the commendation.");

        for (var i = 0; i < preferredTargets.Count; i++)
        {
            ImGui.PushID(i);
            var target = preferredTargets[i];
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputText($"##PriorityTarget{i}", ref target, 128))
            {
                preferredTargets[i] = target;
                controller.SetPreferredCommendationTargets(preferredTargets);
            }

            if (ImGui.SmallButton("Up") && i > 0)
            {
                (preferredTargets[i - 1], preferredTargets[i]) = (preferredTargets[i], preferredTargets[i - 1]);
                controller.SetPreferredCommendationTargets(preferredTargets);
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("Down") && i < preferredTargets.Count - 1)
            {
                (preferredTargets[i + 1], preferredTargets[i]) = (preferredTargets[i], preferredTargets[i + 1]);
                controller.SetPreferredCommendationTargets(preferredTargets);
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("Remove"))
            {
                preferredTargets.RemoveAt(i);
                controller.SetPreferredCommendationTargets(preferredTargets);
                ImGui.PopID();
                break;
            }
            ImGui.PopID();
        }

        ImGui.SetNextItemWidth(-110);
        ImGui.InputText("##NewPriorityTarget", ref newPreferredTarget, 128);
        ImGui.SameLine();
        if (ImGui.Button("Add player") && !string.IsNullOrWhiteSpace(newPreferredTarget) && preferredTargets.Count < 7)
        {
            if (!preferredTargets.Contains(newPreferredTarget.Trim(), StringComparer.OrdinalIgnoreCase))
                preferredTargets.Add(newPreferredTarget.Trim());
            newPreferredTarget = string.Empty;
            controller.SetPreferredCommendationTargets(preferredTargets);
        }

        ImGui.Spacing();
        ImGui.TextWrapped("Enter character names or Content IDs. If none of the listed players is eligible, the original role fallback is used: DPS → DPS, tanks → healers, healers → tanks. If no matching role is available, another eligible party member is selected.");

        ImGui.Spacing();
        ImGui.TextColored(AccentColor, "Current status");
        ImGui.TextWrapped(controller.CommendationStatus);
    }

    private void DrawMessagesTab()
    {
        ImGui.Spacing();
        DrawSection("Party messages", "Optional messages are sent once in party chat (/p) for each duty.");

        var entryEnabled = controller.EntryMessageEnabled;
        if (ImGui.Checkbox("Send a greeting when entering a duty", ref entryEnabled))
            controller.EntryMessageEnabled = entryEnabled;

        ImGui.Text("Entry message");
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("##EntryMessage", ref entryMessage, 256))
            controller.EntryMessage = entryMessage;

        ImGui.Spacing();
        var completionEnabled = controller.CompletionMessageEnabled;
        if (ImGui.Checkbox("Send a thank-you message when the duty completes", ref completionEnabled))
            controller.CompletionMessageEnabled = completionEnabled;

        ImGui.Text("Completion message");
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("##CompletionMessage", ref completionMessage, 256))
            controller.CompletionMessage = completionMessage;

        ImGui.Spacing();
        ImGui.Text("Message presets");
        if (ImGui.Button("Apply English"))
        {
            entryMessage = "Hello! Thanks in advance!";
            completionMessage = "Thanks for the run! Good game, everyone!";
            controller.EntryMessage = entryMessage;
            controller.CompletionMessage = completionMessage;
        }
        ImGui.SameLine();
        if (ImGui.Button("Apply Japanese"))
        {
            entryMessage = "よろしくお願いします！";
            completionMessage = "ありがとうございました！お疲れ様でした！";
            controller.EntryMessage = entryMessage;
            controller.CompletionMessage = completionMessage;
        }
        ImGui.TextDisabled("Choose a preset to fill both fields, then edit either message freely.");
    }

    private void DrawStatisticsTab()
    {
        ImGui.Spacing();
        DrawSection("Character statistics", "Counters are stored separately for each character.");

        ImGui.BeginChild("##CompletedRunsCard", new Vector2(0, 82), true);
        ImGui.TextDisabled("COMPLETED DUTIES");
        ImGui.TextColored(AccentColor, controller.CompletedRuns.ToString(CultureInfo.InvariantCulture));
        ImGui.EndChild();

        ImGui.BeginChild("##CommendationsCard", new Vector2(0, 82), true);
        ImGui.TextDisabled("COMMENDATIONS RECEIVED BY THIS PLUGIN");
        ImGui.TextColored(AccentColor, controller.TotalCommendations.ToString(CultureInfo.InvariantCulture));
        ImGui.EndChild();

        ImGui.BeginChild("##AverageCommendationsCard", new Vector2(0, 82), true);
        ImGui.TextDisabled("AVERAGE COMMENDATIONS RECEIVED PER DUTY");
        ImGui.TextColored(AccentColor, controller.AverageCommendationsReceivedPerDuty.ToString("F2", CultureInfo.InvariantCulture));
        ImGui.TextDisabled($"{controller.TotalCommendations} received ÷ {controller.CompletedRuns} completed duties");
        ImGui.EndChild();

        ImGui.Spacing();
        if (ImGui.Button("Reset current character statistics"))
            ImGui.OpenPopup("Confirm statistics reset");

        if (ImGui.BeginPopupModal("Confirm statistics reset", ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextWrapped("Are you sure you want to reset this character's completed duties and commendations? This action cannot be undone.");
            ImGui.Spacing();
            if (ImGui.Button("Confirm reset", new Vector2(130, 0)))
            {
                controller.ResetCurrentCharacterStatistics();
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button("Cancel", new Vector2(100, 0)))
                ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }
    }
}

internal sealed partial class MainWindow
{
    private void DrawTraditionalChinese()
    {
        ZhDrawHeader();
        ZhDrawRuntimePanel();
        ZhDrawDependencyPanel();
        if (ImGui.BeginTabBar("##GuildhestLooperTabs"))
        {
            if (ImGui.BeginTabItem("總覽")) { ZhDrawOverviewTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("自動化")) { ZhDrawAutomationTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("推薦隊員")) { ZhDrawCommendationTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("隊伍訊息")) { ZhDrawMessagesTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("統計資料")) { ZhDrawStatisticsTab(); ImGui.EndTabItem(); }
            ImGui.EndTabBar();
        }
        ImGui.Separator();
        ImGui.TextDisabled("公會令循環器  •  /ghl  •  設定會自動儲存於目前的 Dalamud 設定檔。");
    }

    private void DrawLanguageSelector()
    {
        ImGui.SetNextItemWidth(180);
        var languageIndex = configuration.Language == "zh-TW" ? 1 : 0;
        if (ImGui.BeginCombo("語言 / Language", languageIndex == 0 ? "English" : "繁體中文"))
        {
            if (ImGui.Selectable("English", languageIndex == 0))
            {
                configuration.Language = "en";
                saveConfiguration();
                
            }
            if (ImGui.Selectable("繁體中文", languageIndex == 1))
            {
                configuration.Language = "zh-TW";
                saveConfiguration();
                
            }
            ImGui.EndCombo();
        }
        ImGui.Separator();
    }

    private void ZhDrawHeader()
    {
        ImGui.TextColored(AccentColor, "GUILDHEST LOOPER");
        ImGui.SameLine();
        ImGui.TextDisabled($"v{typeof(Plugin).Assembly.GetName().Version?.ToString(3) ?? "?"}  |  測試版");
        ImGui.Text("裝甲之下（Under the Armor）  ·  任務搜尋器自動化");
        ImGui.Separator();
    }

    private void ZhDrawRuntimePanel()
    {
        ImGui.BeginChild("##RuntimePanel", new Vector2(0, 88), true);
        ImGui.TextDisabled("自動化狀態");
        ImGui.SameLine();
        ImGui.TextColored(controller.Enabled ? GoodColor : MutedColor, controller.Enabled ? "執行中" : "已停止");
        ImGui.SameLine();
        ImGui.SetCursorPosX(Math.Max(ImGui.GetCursorPosX(), ImGui.GetWindowWidth() - 172));
        if (ImGui.Button(controller.Enabled ? "停止循環" : "開始循環", new Vector2(148, 28)))
            controller.SetEnabled(!controller.Enabled);
        ImGui.TextWrapped(ZhTranslateStatus(controller.Status));
        ImGui.EndChild();
    }

    private void ZhDrawDependencyPanel()
    {
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var cardWidth = Math.Max(120f, (ImGui.GetContentRegionAvail().X - spacing) / 2f);
        ImGui.BeginChild("##BossModCard", new Vector2(cardWidth, 104), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.TextDisabled("戰鬥模組  /  BOSSMOD VBM");
        ImGui.TextColored(controller.BossModReady ? GoodColor : WarningColor, controller.BossModReady ? "就緒" : "無法使用");
        ImGui.TextWrapped(ZhTranslateStatus(controller.BossModStatus));
        ImGui.EndChild();
        ImGui.SameLine();
        ImGui.BeginChild("##VnavCard", new Vector2(0, 104), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.TextDisabled("導航模組  /  VNAVMESH");
        ImGui.TextColored(!controller.VnavBossApproachEnabled || controller.VnavReady ? GoodColor : WarningColor,
            !controller.VnavBossApproachEnabled ? "選用／未啟用" : controller.VnavReady ? "就緒" : "無法使用");
        ImGui.TextWrapped(ZhTranslateStatus(controller.VnavStatus));
        ImGui.EndChild();
        if (!string.IsNullOrWhiteSpace(controller.DependencyWarning))
        {
            ImGui.Spacing();
            ImGui.TextColored(WarningColor, "相依插件提示");
            ImGui.PushTextWrapPos();
            ImGui.TextWrapped(ZhTranslateStatus(controller.DependencyWarning));
            ImGui.PopTextWrapPos();
            ImGui.TextDisabled(controller.DependenciesReady
                ? "循環目前仍為停止狀態。請排除提示中的問題後再重新啟動。"
                : "請安裝、啟用並載入原版 BossMod/VBM，並確認 VBM Default 與 VBM AI 預設存在。");
        }
    }

    private static void ZhDrawSection(string title, string description)
    {
        ImGui.TextColored(AccentColor, title);
        ImGui.TextDisabled(description);
        ImGui.Separator();
    }

    private void ZhDrawOverviewTab()
    {
        ImGui.Spacing();
        ZhDrawSection("目前狀態", "查看自動化狀態與下一輪排隊流程。");
        ZhDrawInfoRow("任務", "裝甲之下（Under the Armor）");
        ZhDrawInfoRow("排隊方式", "標準任務搜尋器");
        ZhDrawInfoRow("重新排隊間隔", $"{controller.RequeueDelaySeconds} 秒");
        ImGui.Spacing();
        ZhDrawSection("相依插件狀態", "循環需要 BossMod VBM 職業循環與 AI 功能正常運作。");
        ImGui.BulletText($"BossMod VBM：{ZhTranslateStatus(controller.BossModStatus)}");
        ImGui.BulletText($"VNAV 尋路：{ZhTranslateStatus(controller.VnavStatus)}");
        ImGui.TextColored(controller.DependenciesReady ? GoodColor : WarningColor,
            controller.DependenciesReady ? "必要相依功能已就緒。" : "BossMod 或 VNAV 相依功能尚未就緒。");
    }

    private static void ZhDrawInfoRow(string label, string value)
    {
        ImGui.TextDisabled(label);
        ImGui.SameLine(190);
        ImGui.Text(value);
    }

    private void ZhDrawAutomationTab()
    {
        ImGui.Spacing();
        ZhDrawSection("任務循環", "設定插件如何接受、進入並重複進行任務。");
        var enabled = controller.AutoAcceptDutyPop;
        if (ImGui.Checkbox("自動接受任務搜尋器的進本確認", ref enabled)) controller.AutoAcceptDutyPop = enabled;
        ImGui.Spacing();
        var requeueDelay = controller.RequeueDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("離開任務後重新排隊間隔（秒）", ref requeueDelay)) controller.RequeueDelaySeconds = requeueDelay;
        ImGui.TextDisabled("預設：1 秒。最短：1 秒。最長：120 秒。");
        ImGui.Spacing();
        ZhDrawSection("VNAV Boss 尋路", "非坦克職業會等待隊伍坦克先起步；坦克則會先移動到 Boss 的隊伍對側建立初始站位，再將戰鬥移動交還 BossMod AI。");
        var vnavApproach = controller.VnavBossApproachEnabled;
        if (ImGui.Checkbox("進入任務後使用 VNAV 自動接近 Boss", ref vnavApproach)) controller.VnavBossApproachEnabled = vnavApproach;
        ImGui.TextDisabled("會停在 Boss 與玩家碰撞判定範圍之外；不使用遊戲內建的向前自動奔跑。");
        ImGui.Spacing();
        ZhDrawSection("自動離開任務", "偵測到任務完成畫面後，可選擇延遲自動離開。");
        var autoLeave = controller.AutoLeaveAfterDuty;
        if (ImGui.Checkbox("任務完成後自動離開", ref autoLeave)) controller.AutoLeaveAfterDuty = autoLeave;
        var exitDelay = controller.ExitDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("離開延遲（秒）", ref exitDelay)) controller.ExitDelaySeconds = exitDelay;
        ImGui.TextDisabled("倒數會在偵測到任務完成時開始。");
    }

    private void ZhDrawCommendationTab()
    {
        ImGui.Spacing();
        ZhDrawSection("自動推薦隊員", "指定優先推薦的隊員，或讓插件依職能自動選擇符合條件的玩家。");
        var autoCommendation = controller.AutoCommendationEnabled;
        if (ImGui.Checkbox("自動推薦一名隊伍成員", ref autoCommendation)) controller.AutoCommendationEnabled = autoCommendation;
        ImGui.Spacing();
        ImGui.Text("推薦優先清單（由上而下）");
        ImGui.TextDisabled("清單中第一位符合條件的玩家會收到推薦。");
        for (var i = 0; i < preferredTargets.Count; i++)
        {
            ImGui.PushID(i);
            var target = preferredTargets[i];
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputText($"##PriorityTarget{i}", ref target, 128))
            {
                preferredTargets[i] = target;
                controller.SetPreferredCommendationTargets(preferredTargets);
            }
            if (ImGui.SmallButton("上移") && i > 0)
            {
                (preferredTargets[i - 1], preferredTargets[i]) = (preferredTargets[i], preferredTargets[i - 1]);
                controller.SetPreferredCommendationTargets(preferredTargets);
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("下移") && i < preferredTargets.Count - 1)
            {
                (preferredTargets[i + 1], preferredTargets[i]) = (preferredTargets[i], preferredTargets[i + 1]);
                controller.SetPreferredCommendationTargets(preferredTargets);
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("移除"))
            {
                preferredTargets.RemoveAt(i);
                controller.SetPreferredCommendationTargets(preferredTargets);
                ImGui.PopID();
                break;
            }
            ImGui.PopID();
        }
        ImGui.SetNextItemWidth(-110);
        ImGui.InputText("##NewPriorityTarget", ref newPreferredTarget, 128);
        ImGui.SameLine();
        if (ImGui.Button("新增玩家") && !string.IsNullOrWhiteSpace(newPreferredTarget) && preferredTargets.Count < 7)
        {
            if (!preferredTargets.Contains(newPreferredTarget.Trim(), StringComparer.OrdinalIgnoreCase)) preferredTargets.Add(newPreferredTarget.Trim());
            newPreferredTarget = string.Empty;
            controller.SetPreferredCommendationTargets(preferredTargets);
        }
        ImGui.Spacing();
        ImGui.TextWrapped("可輸入角色名稱或 Content ID。若清單中沒有人符合推薦條件，將使用職能備援規則：輸出職優先推薦輸出職、坦克優先推薦治療職、治療職優先推薦坦克。若沒有符合職能的玩家，則改選其他符合條件的隊員。");
        ImGui.Spacing();
        ImGui.TextColored(AccentColor, "目前推薦狀態");
        ImGui.TextWrapped(ZhTranslateStatus(controller.CommendationStatus));
    }

    private void ZhDrawMessagesTab()
    {
        ImGui.Spacing();
        ZhDrawSection("隊伍頻道訊息", "可選擇在每次進入或完成任務時，向隊伍頻道（/p）傳送一次訊息。");
        var entryEnabled = controller.EntryMessageEnabled;
        if (ImGui.Checkbox("進入任務時傳送問候訊息", ref entryEnabled)) controller.EntryMessageEnabled = entryEnabled;
        ImGui.Text("進本訊息");
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("##EntryMessage", ref entryMessage, 256)) controller.EntryMessage = entryMessage;
        ImGui.Spacing();
        var completionEnabled = controller.CompletionMessageEnabled;
        if (ImGui.Checkbox("任務完成時傳送感謝訊息", ref completionEnabled)) controller.CompletionMessageEnabled = completionEnabled;
        ImGui.Text("完成訊息");
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("##CompletionMessage", ref completionMessage, 256)) controller.CompletionMessage = completionMessage;
        ImGui.Spacing();
        ImGui.Text("訊息範本");
        if (ImGui.Button("套用英文範本"))
        {
            entryMessage = "Hello! Thanks in advance!";
            completionMessage = "Thanks for the run! Good game, everyone!";
            controller.EntryMessage = entryMessage;
            controller.CompletionMessage = completionMessage;
        }
        ImGui.SameLine();
        if (ImGui.Button("套用日文範本"))
        {
            entryMessage = "よろしくお願いします！";
            completionMessage = "ありがとうございました！お疲れ様でした！";
            controller.EntryMessage = entryMessage;
            controller.CompletionMessage = completionMessage;
        }
        ImGui.TextDisabled("選擇範本後會填入兩個欄位，你仍可自由修改訊息內容。");
    }

    private void ZhDrawStatisticsTab()
    {
        ImGui.Spacing();
        ZhDrawSection("角色統計資料", "統計數據會依照不同角色分開保存。");
        ImGui.BeginChild("##CompletedRunsCard", new Vector2(0, 82), true);
        ImGui.TextDisabled("已完成任務場數");
        ImGui.TextColored(AccentColor, controller.CompletedRuns.ToString(CultureInfo.InvariantCulture));
        ImGui.EndChild();
        ImGui.BeginChild("##CommendationsCard", new Vector2(0, 82), true);
        ImGui.TextDisabled("由本插件期間取得的最優隊員推薦數");
        ImGui.TextColored(AccentColor, controller.TotalCommendations.ToString(CultureInfo.InvariantCulture));
        ImGui.EndChild();
        ImGui.BeginChild("##AverageCommendationsCard", new Vector2(0, 82), true);
        ImGui.TextDisabled("每場平均取得推薦數");
        ImGui.TextColored(AccentColor, controller.AverageCommendationsReceivedPerDuty.ToString("F2", CultureInfo.InvariantCulture));
        ImGui.TextDisabled($"{controller.TotalCommendations} 次推薦 ÷ {controller.CompletedRuns} 場已完成任務");
        ImGui.EndChild();
        ImGui.Spacing();
        if (ImGui.Button("重設目前角色統計資料")) ImGui.OpenPopup("確認重設統計資料");
        if (ImGui.BeginPopupModal("確認重設統計資料", ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.TextWrapped("確定要重設此角色的已完成任務場數與推薦數嗎？此操作無法復原。");
            ImGui.Spacing();
            if (ImGui.Button("確認重設", new Vector2(130, 0)))
            {
                controller.ResetCurrentCharacterStatistics();
                ImGui.CloseCurrentPopup();
            }
            ImGui.SameLine();
            if (ImGui.Button("取消", new Vector2(100, 0))) ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }
    }

    private static string ZhTranslateStatus(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;
        var exact = value switch
        {
            "Stopped" => "已停止",
            "Ready to queue" => "已就緒，等待排隊",
            "Loading area..." => "正在載入區域……",
            "Duty in progress" => "任務進行中",
            "Already in a duty; VNAV will approach the Boss" => "已在任務中；VNAV 將自動接近 Boss",
            "Auto-commendation is ready" => "自動推薦功能已就緒",
            "Could not locate game commendation functions; auto-commendation disabled" => "找不到遊戲內推薦功能；已停用自動推薦",
            "Waiting for duty results" => "等待任務結算",
            "Auto-commendation is disabled in PvP" => "PvP 狀態下不支援自動推薦",
            "Commendation functions are unavailable; skipping" => "推薦功能目前無法使用，略過本次推薦",
            "Waiting for eligible commendation candidates" => "等待符合條件的推薦對象",
            "No eligible party members found" => "找不到符合條件的隊伍成員",
            "Could not find an eligible player" => "找不到符合條件的玩家",
            "Leave-duty command sent" => "已送出離開任務指令",
            "The game rejected the leave command; retrying in 2s" => "遊戲拒絕離開任務指令，將於 2 秒後重試",
            "Commence button clicked" => "已點擊開始任務",
            "VNAV is stopping the previous route before switching Boss targets" => "VNAV 正在停止上一條路線，準備切換 Boss 目標",
            "VNAV waiting for local player data" => "VNAV 正在等待玩家資料載入",
            "VNAV is stopping at the Boss approach range" => "VNAV 正在 Boss 接近距離外停止",
            "At Boss approach range — BossMod AI controls combat movement" => "已抵達 Boss 接近距離；戰鬥移動交由 BossMod AI 控制",
            "Waiting for the party tank to appear" => "等待隊伍坦克載入",
            "Waiting for the opening barrier to clear before tracking the party tank" => "等待入口藍色屏障消失，再開始記錄坦克移動",
            "Opening barrier cleared; tracking party tank movement" => "入口屏障已消失，開始監測坦克移動",
            "Waiting for the party tank to start moving" => "等待隊伍坦克先行出發",
            "Waiting for the opening barrier; BossMod global AI is paused" => "等待入口屏障消失；已暫停 BossMod 全域 AI",
            "Waiting for the opening barrier; BossMod movement is suppressed" => "等待入口屏障消失；已禁止 BossMod 移動",
            "Waiting for the party tank; BossMod global AI is paused" => "等待隊伍坦克出發；已暫停 BossMod 全域 AI",
            "Waiting for the party tank; BossMod movement is suppressed" => "等待隊伍坦克出發；已禁止 BossMod 移動",
            "Could not pause BossMod opening movement; using the regular approach" => "無法暫停 BossMod 開場移動；改用一般接近流程",
            "Party tank started moving; beginning Boss approach" => "偵測到坦克已開始移動；開始接近 Boss",
            "No party tank detected; proceeding with Boss approach" => "未偵測到隊伍坦克；改為直接接近 Boss",
            "Tank opening position established — BossMod AI controls combat movement" => "坦克初始站位完成；戰鬥移動交由 BossMod AI 控制",
            "VNAV is stopping at the tank opening position" => "VNAV 正在坦克初始站位停止",
            "VNAV is preparing the Boss route..." => "VNAV 正在準備前往 Boss 的路線……",
            "VNAV is busy with another route; waiting before approaching the Boss" => "VNAV 正在執行其他路線，等待完成後再接近 Boss",
            "Waiting for VNAV navmesh to load for this duty" => "等待此任務的 VNAV 導航網格載入",
            "Checking..." => "檢查中……",
            "Not loaded / preset IPC unavailable" => "未載入／預設 IPC 無法使用",
            "Detected, but active-preset IPC is unavailable" => "已偵測到 BossMod，但無法使用預設 IPC",
            "Detected, but VBM Default preset is missing" => "已偵測到 BossMod，但找不到 VBM Default 預設",
            "Detected, but VBM AI preset is missing" => "已偵測到 BossMod，但找不到 VBM AI 預設",
            "Failed to activate VBM presets" => "啟用 VBM 預設失敗",
            "Preset activation could not be verified" => "無法確認 VBM 預設是否成功啟用",
            "AI configuration IPC unavailable" => "BossMod AI 設定 IPC 無法使用",
            "Could not force global AI on" => "無法強制啟用 BossMod 全域 AI",
            "AI auto-target control unavailable" => "BossMod AI 自動選取目標控制項無法使用",
            "Preset activation unavailable" => "無法使用預設啟用功能",
            "Not responding" => "沒有回應",
            "Failed to activate default preset" => "啟用預設循環失敗",
            "Loaded — navmesh ready" => "已載入 — 導航網格就緒",
            "Loaded — waiting for duty navmesh" => "已載入 — 等待任務導航網格",
            "IPC error checking navmesh readiness" => "檢查導航網格狀態時發生 IPC 錯誤",
            "vnavmesh is not loaded or its movement IPC is unavailable" => "vnavmesh 尚未載入，或移動 IPC 無法使用",
            "vnavmesh navmesh is still loading for this duty." => "此任務的 vnavmesh 導航網格仍在載入。",
            "vnavmesh is already executing another route." => "vnavmesh 正在執行其他路線。",
            "vnavmesh rejected the pathfinding request." => "vnavmesh 拒絕了尋路請求。",
            "Pathfinding and moving to Boss" => "正在尋路並前往 Boss",
            "VNAV approach stopped" => "VNAV 接近流程已停止",
            _ => value
        };
        if (exact != value) return exact;
        if (value.StartsWith("Enabled — waiting for character login", StringComparison.Ordinal)) return "已啟用，等待角色登入";
        if (value.StartsWith("Cannot start: vnavmesh", StringComparison.Ordinal)) return "無法啟動：尚未載入 vnavmesh";
        if (value.StartsWith("Cannot start: required combat plugins", StringComparison.Ordinal)) return "無法啟動：必要戰鬥插件未就緒或無法啟用";
        if (value.StartsWith("Logged out / disconnected", StringComparison.Ordinal)) return "角色已登出／斷線，等待同一角色重新連線";
        if (value.StartsWith("Reconnected —", StringComparison.Ordinal)) return "已重新連線：" + value["Reconnected —".Length..].Trim();
        if (value.StartsWith("Stopped:", StringComparison.Ordinal)) return "已停止：" + value["Stopped:".Length..].Trim();
        if (value.StartsWith("Stopped —", StringComparison.Ordinal)) return "已停止：" + value["Stopped —".Length..].Trim();
        if (value.StartsWith("Re-queueing in ", StringComparison.Ordinal)) return "將於 " + value["Re-queueing in ".Length..].Replace("s", " 秒後重新排隊");
        if (value.StartsWith("Duty completed. Re-queueing in ", StringComparison.Ordinal)) return "任務完成，將於 " + value["Duty completed. Re-queueing in ".Length..].Replace("s", " 秒後重新排隊");
        if (value.StartsWith("Duty matched;", StringComparison.Ordinal)) return value.Contains("waiting to accept", StringComparison.Ordinal) ? "已配對到任務，等待自動接受" : "已配對到任務，請手動接受";
        if (value.StartsWith("Accepted;", StringComparison.Ordinal)) return "已接受任務，等待進入副本";
        if (value == "In queue...") return "排隊中……";
        if (value.StartsWith("Queue request sent", StringComparison.Ordinal)) return "已送出排隊請求，等待遊戲回應……";
        if (value.StartsWith("Waiting for the party tank; could not reserve movement for VNAV:", StringComparison.Ordinal)) return "等待坦克出發；VNAV 移動控制準備失敗：" + value["Waiting for the party tank; could not reserve movement for VNAV:".Length..].Trim();
        if (value.StartsWith("Waiting for the party tank; BossMod AI could not be resumed:", StringComparison.Ordinal)) return "等待坦克出發；BossMod AI 恢復失敗：" + value["Waiting for the party tank; BossMod AI could not be resumed:".Length..].Trim();
        if (value.StartsWith("VNAV positioning beyond Boss", StringComparison.Ordinal)) return value.Replace("VNAV positioning beyond Boss", "VNAV 正在前往 Boss 的隊伍對側站位");
        if (value.StartsWith("VNAV pathfinding to Boss", StringComparison.Ordinal)) return value.Replace("VNAV pathfinding to Boss", "VNAV 正在尋路接近 Boss");
        if (value.StartsWith("VNAV navigating to Boss", StringComparison.Ordinal)) return value.Replace("VNAV navigating to Boss", "VNAV 正在前往 Boss");
        if (value.StartsWith("Commendation given to: ", StringComparison.Ordinal)) return "已推薦隊員：" + value["Commendation given to: ".Length..];
        if (value.StartsWith("Available —", StringComparison.Ordinal)) return "可用 —" + value["Available —".Length..];
        if (value.StartsWith("Loaded —", StringComparison.Ordinal)) return "已載入 —" + value["Loaded —".Length..];
        if (value == "READY") return "就緒";
        if (value == "UNAVAILABLE") return "無法使用";
        return value;
    }
}

internal sealed class PluginConfiguration : IPluginConfiguration
{
    public int Version { get; set; } = 9;
    public string Language { get; set; } = "en";
    // Legacy fields retained for backwards-compatible profile deserialization; native Auto-run is no longer used.
    public bool AutoRunAfterTenSeconds { get; set; } = false;
    public int AutoRunDelaySeconds { get; set; } = 10;
    public bool UseVnavBossApproach { get; set; } = true;
    public bool AutoAcceptDutyPop { get; set; } = true;
    public int RequeueDelaySeconds { get; set; } = 1;
    public bool AutoCommendationEnabled { get; set; } = true;
    public string PreferredCommendationTarget { get; set; } = string.Empty;
    public List<string> PreferredCommendationTargets { get; set; } = new();
    public bool AutoLeaveAfterDuty { get; set; } = true;
    public int ExitDelaySeconds { get; set; } = 15;
    public bool EntryMessageEnabled { get; set; } = true;
    public string EntryMessage { get; set; } = "よろしくお願いします！";
    public bool CompletionMessageEnabled { get; set; } = true;
    public string CompletionMessage { get; set; } = "ありがとうございました！お疲れ様でした！";
    public Dictionary<string, CharacterStatistics> Characters { get; set; } = new();
}

internal static unsafe class NativeChatSender
{
    public static bool TrySendPartyMessage(string message, IPluginLog log)
    {
        var normalized = (message ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (string.IsNullOrWhiteSpace(normalized))
            return false;

        var command = $"/p {normalized}";
        var bytes = Encoding.UTF8.GetBytes(command);
        if (bytes.Length > 500)
        {
            log.Warning("Party greeting was not sent because it exceeds the game's 500-byte chat limit.");
            return false;
        }

        Utf8String* nativeMessage = null;
        try
        {
            nativeMessage = Utf8String.FromSequence(bytes.NullTerminate());
            var uiModule = UIModule.Instance();
            if (uiModule == null || nativeMessage == null)
            {
                log.Warning("Party greeting was not sent because the game chat interface is unavailable.");
                return false;
            }

            uiModule->ProcessChatBoxEntry(nativeMessage);
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to submit party greeting to the game chat input.");
            return false;
        }
        finally
        {
            if (nativeMessage != null)
                nativeMessage->Dtor(true);
        }
    }
}

internal sealed class CharacterStatistics
{
    public int CompletedRuns { get; set; }
    public int TotalCommendations { get; set; }
    public int LastKnownPlayerCommendations { get; set; }
    public bool HasCommendationBaseline { get; set; }
}
