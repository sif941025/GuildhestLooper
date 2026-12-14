using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Party;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace PoeticsFactory;

internal sealed unsafe class DutyAutomationController
{
    private const uint PortaDecumanaContentId = 830;
    private readonly DependencyMonitor dependencies;
    private readonly PluginConfiguration configuration;
    private readonly ICondition condition;
    private readonly IGameGui gameGui;
    private readonly IClientState clientState;
    private readonly IPluginLog log;
    private readonly AutoCommendation commendation;
    private readonly StylistIntegration stylist;
    private readonly IPartyList partyList;

    private bool enabled;
    private FarmingMode activeMode;
    private bool waitingForStylist;
    private bool npcRegisterSubmitted;
    private DateTime npcFlowStartedUtc = DateTime.MinValue;
    private DateTime lastNpcMenuRequestUtc = DateTime.MinValue;
    private DateTime lastNpcRegisterAttemptUtc = DateTime.MinValue;
    private DateTime npcCommenceClickedAtUtc = DateTime.MinValue;
    private DateTime nextNpcSupportAttemptUtc = DateTime.MinValue;
    private bool wasInDuty;
    private bool dutyCompleted;
    private bool commenceClicked;
    private DateTime lastQueueRequestUtc = DateTime.MinValue;
    private DateTime requeueAtUtc = DateTime.MinValue;
    private DateTime lastConfirmAttemptUtc = DateTime.MinValue;
    private DateTime leaveAtUtc = DateTime.MinValue;
    private DateTime lastLeaveAttemptUtc = DateTime.MinValue;
    private DateTime nextCombatCheckUtc = DateTime.MinValue;

    public bool IsRunning => enabled;
    public string Status { get; private set; } = "Stopped";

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

    public bool AutoLeaveAfterDuty
    {
        get => configuration.AutoLeaveAfterDuty;
        set { configuration.AutoLeaveAfterDuty = value; saveConfiguration(); }
    }

    public int ExitDelaySeconds
    {
        get => configuration.ExitDelaySeconds;
        set { configuration.ExitDelaySeconds = Math.Clamp(value, 0, 300); saveConfiguration(); }
    }

    public bool AutoCommendationEnabled
    {
        get => configuration.AutoCommendationEnabled;
        set { configuration.AutoCommendationEnabled = value; saveConfiguration(); }
    }

    public string CommendationStatus => activeMode == FarmingMode.NpcSupport ? "Not applicable to NPC Duty Support." : commendation.Status;

    private readonly Action saveConfiguration;

    public DutyAutomationController(
        DependencyMonitor dependencies,
        PluginConfiguration configuration,
        ICondition condition,
        IGameGui gameGui,
        IClientState clientState,
        IPluginLog log,
        AutoCommendation commendation,
        StylistIntegration stylist,
        IPartyList partyList,
        Action saveConfiguration)
    {
        this.dependencies = dependencies;
        this.configuration = configuration;
        this.condition = condition;
        this.gameGui = gameGui;
        this.clientState = clientState;
        this.log = log;
        this.commendation = commendation;
        this.stylist = stylist;
        this.partyList = partyList;
        this.saveConfiguration = saveConfiguration;
    }

    public bool Start(FarmingMode mode)
    {
        if (enabled)
        {
            Status = "Automation is already running.";
            return false;
        }

        if (!configuration.RiskAcknowledged)
        {
            Status = "Acknowledge the automation risk notice on the Overview tab before starting.";
            return false;
        }

        if (!clientState.IsLoggedIn)
        {
            Status = "Cannot start while logged out.";
            return false;
        }

        if (condition[ConditionFlag.BoundByDuty] || condition[ConditionFlag.BetweenAreas])
        {
            Status = "Start the loop outside a duty and after area loading finishes.";
            return false;
        }

        if (mode == FarmingMode.NpcSupport && partyList.Count() > 1)
        {
            Status = "Duty Support requires you to leave your current player party first.";
            return false;
        }

        dependencies.Refresh();
        if (!dependencies.AutomationDependenciesReady)
        {
            Status = "Cannot start: a required plugin is unavailable. Check the dependency cards.";
            log.Warning("Start blocked. BossMod: {BossMod}; vnavmesh: {Vnav}; TextAdvance: {TextAdvance}.",
                dependencies.BossModStatus, dependencies.VnavStatus, dependencies.TextAdvanceStatus);
            return false;
        }

        if (!dependencies.TryEnableCombat(out var combatMessage))
        {
            Status = $"Cannot start: {combatMessage}";
            return false;
        }

        activeMode = mode;
        enabled = true;
        wasInDuty = false;
        dutyCompleted = false;
        commenceClicked = false;
        waitingForStylist = false;
        npcRegisterSubmitted = false;
        npcFlowStartedUtc = DateTime.UtcNow;
        lastNpcMenuRequestUtc = DateTime.MinValue;
        lastNpcRegisterAttemptUtc = DateTime.MinValue;
        npcCommenceClickedAtUtc = DateTime.MinValue;
        nextNpcSupportAttemptUtc = DateTime.MinValue;
        lastQueueRequestUtc = DateTime.MinValue;
        requeueAtUtc = DateTime.MinValue;
        lastConfirmAttemptUtc = DateTime.MinValue;
        leaveAtUtc = DateTime.MinValue;
        lastLeaveAttemptUtc = DateTime.MinValue;
        nextCombatCheckUtc = DateTime.UtcNow.AddSeconds(3);
        commendation.ResetDuty();

        if (configuration.AutoRefreshGearsetsWithStylist)
        {
            if (!stylist.TryBeginUpdateAll(out var stylistMessage))
            {
                enabled = false;
                dependencies.RestoreCombat();
                Status = $"Cannot start: {stylistMessage}";
                return false;
            }

            waitingForStylist = true;
            Status = "Waiting for Stylist to finish its gearset update before farming.";
        }
        else
        {
            Status = mode == FarmingMode.NpcSupport
                ? "Ready — opening Duty Support for The Porta Decumana."
                : "Ready — queueing The Porta Decumana through Duty Finder.";
        }

        log.Information("{Mode} farming loop started. BossMod: {Message}",
            mode == FarmingMode.NpcSupport ? "NPC Duty Support" : "Party Duty Finder", combatMessage);
        return true;
    }

    public void Stop(string reason)
    {
        if (!enabled)
        {
            Status = reason;
            return;
        }

        enabled = false;
        wasInDuty = false;
        dutyCompleted = false;
        commenceClicked = false;
        waitingForStylist = false;
        npcRegisterSubmitted = false;
        lastQueueRequestUtc = DateTime.MinValue;
        requeueAtUtc = DateTime.MinValue;
        lastConfirmAttemptUtc = DateTime.MinValue;
        leaveAtUtc = DateTime.MinValue;
        lastLeaveAttemptUtc = DateTime.MinValue;
        dependencies.RestoreCombat();
        Status = reason;
        log.Information("Automation stopped: {Reason}", reason);
    }

    public void OnDutyCompleted()
    {
        if (!enabled || !wasInDuty || dutyCompleted)
            return;

        MarkDutyCompleted("Dalamud duty completion event");
    }

    public void Update()
    {
        if (!enabled)
            return;

        if (!clientState.IsLoggedIn)
        {
            Status = "Paused — waiting for character login.";
            return;
        }

        var now = DateTime.UtcNow;

        if (waitingForStylist)
        {
            if (stylist.IsUpdatePending)
            {
                Status = stylist.Status;
                return;
            }

            waitingForStylist = false;
            if (stylist.Status.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
                stylist.Status.Contains("IPC failed", StringComparison.OrdinalIgnoreCase))
            {
                Stop($"Stopped: Stylist update could not be verified. {stylist.Status}");
                return;
            }

            Status = activeMode == FarmingMode.NpcSupport
                ? "Stylist update finished — preparing Duty Support."
                : "Stylist update finished — preparing Duty Finder.";
        }

        if (now >= nextCombatCheckUtc)
        {
            if (!dependencies.EnsureCombat(out var reason))
            {
                Stop($"Stopped: BossMod is no longer ready. {reason}");
                return;
            }
            nextCombatCheckUtc = now.AddSeconds(3);
        }

        var contentsFinder = ContentsFinder.Instance();
        var queueState = contentsFinder == null ? ContentsFinderQueueState.None : contentsFinder->QueueInfo.QueueState;

        if (condition[ConditionFlag.BetweenAreas])
        {
            Status = "Loading area...";
            return;
        }

        var inDuty = condition[ConditionFlag.BoundByDuty] || queueState == ContentsFinderQueueState.InContent;
        if (inDuty)
        {
            if (!wasInDuty)
            {
                wasInDuty = true;
                dutyCompleted = false;
                commenceClicked = false;
                npcRegisterSubmitted = false;
                leaveAtUtc = DateTime.MinValue;
                commendation.ResetDuty();
                Status = activeMode == FarmingMode.NpcSupport
                    ? "Duty Support run is in progress."
                    : "The Porta Decumana is in progress.";
                log.Information("Entered The Porta Decumana through {Mode}.",
                    activeMode == FarmingMode.NpcSupport ? "Duty Support" : "Duty Finder");
            }

            if (activeMode == FarmingMode.PartyFinder && !dutyCompleted && commendation.HasCandidates)
                MarkDutyCompleted("Commendation candidates became available");

            if (dutyCompleted)
                UpdatePostDuty(now);
            return;
        }

        if (wasInDuty)
        {
            wasInDuty = false;
            commendation.ResetDuty();
            if (!dutyCompleted)
            {
                Stop("Duty ended without a completion signal. Loop paused to avoid re-queueing after an unexpected exit.");
                return;
            }

            dutyCompleted = false;
            commenceClicked = false;
            npcRegisterSubmitted = false;
            npcFlowStartedUtc = now;
            lastNpcMenuRequestUtc = DateTime.MinValue;
            lastNpcRegisterAttemptUtc = DateTime.MinValue;
            npcCommenceClickedAtUtc = DateTime.MinValue;
            nextNpcSupportAttemptUtc = DateTime.MinValue;
            leaveAtUtc = DateTime.MinValue;
            lastLeaveAttemptUtc = DateTime.MinValue;
            lastQueueRequestUtc = DateTime.MinValue;
            requeueAtUtc = now.AddSeconds(RequeueDelaySeconds);
            Status = $"Duty completed. Re-queueing in {RequeueDelaySeconds}s.";
            log.Information("The Porta Decumana completed. Next registration attempt in {Delay}s.", RequeueDelaySeconds);
            return;
        }

        if (activeMode == FarmingMode.NpcSupport)
        {
            if (npcRegisterSubmitted)
            {
                if (commenceClicked)
                {
                    if (now - npcCommenceClickedAtUtc > TimeSpan.FromSeconds(75))
                    {
                        Stop("Duty Support commencement was accepted but the duty did not start within 75 seconds.");
                        return;
                    }

                    Status = "Commence accepted — waiting to enter The Porta Decumana.";
                    return;
                }

                if (IsCommenceConfirmationVisible())
                {
                    if (AutoAcceptDutyPop)
                    {
                        Status = "Duty Support registered — accepting the Commence prompt.";
                        TryAcceptDutyPop(now);
                    }
                    else
                    {
                        Status = "Duty Support registered — accept the Commence prompt manually.";
                    }
                    return;
                }

                if (now - lastNpcRegisterAttemptUtc < TimeSpan.FromSeconds(45))
                {
                    Status = "Waiting for Duty Support to open the Commence confirmation.";
                    return;
                }

                npcRegisterSubmitted = false;
                commenceClicked = false;
                npcFlowStartedUtc = now;
                lastNpcMenuRequestUtc = DateTime.MinValue;
                Status = "Duty Support did not open a confirmation. Retrying registration.";
                log.Warning("Duty Support registration confirmation did not appear within 45 seconds; retrying.");
            }

            if (requeueAtUtc > now)
            {
                var remaining = Math.Max(0, (int)Math.Ceiling((requeueAtUtc - now).TotalSeconds));
                Status = $"Re-queueing in {remaining}s.";
                return;
            }

            QueueNpcSupport(now);
            return;
        }

        if (queueState == ContentsFinderQueueState.Ready || condition[ConditionFlag.WaitingForDutyFinder])
        {
            if (AutoAcceptDutyPop)
            {
                Status = "Duty matched — waiting for the commence button.";
                TryAcceptDutyPop(now);
            }
            else
            {
                Status = "Duty matched — accept manually.";
            }
            return;
        }

        if (queueState is ContentsFinderQueueState.Pending or ContentsFinderQueueState.Queued or ContentsFinderQueueState.Accepted
            || condition[ConditionFlag.InDutyQueue])
        {
            commenceClicked = false;
            Status = queueState == ContentsFinderQueueState.Accepted
                ? "Accepted — waiting to enter the duty."
                : "Queued for The Porta Decumana.";
            lastQueueRequestUtc = DateTime.MinValue;
            return;
        }

        if (requeueAtUtc > now)
        {
            var remaining = Math.Max(0, (int)Math.Ceiling((requeueAtUtc - now).TotalSeconds));
            Status = $"Re-queueing in {remaining}s.";
            return;
        }

        if (lastQueueRequestUtc != DateTime.MinValue && now - lastQueueRequestUtc < TimeSpan.FromSeconds(20))
        {
            Status = "Queue request sent — waiting for Duty Finder.";
            return;
        }

        QueuePortaDecumana(now);
    }

    private void QueueNpcSupport(DateTime now)
    {
        if (now < nextNpcSupportAttemptUtc)
            return;

        nextNpcSupportAttemptUtc = now.AddMilliseconds(500);

        if (now - npcFlowStartedUtc > TimeSpan.FromSeconds(75))
        {
            Stop("Duty Support did not become ready within 75 seconds. Check that The Porta Decumana is unlocked and available in the Duty Support menu.");
            return;
        }

        var agent = AgentDawnStory.Instance();
        if (agent == null)
        {
            Status = "Duty Support agent is not available yet.";
            return;
        }

        if (!agent->IsAddonReady() || agent->Data == null)
        {
            if (now - lastNpcMenuRequestUtc >= TimeSpan.FromSeconds(5))
            {
                var rapture = RaptureAtkModule.Instance();
                if (rapture == null)
                {
                    Status = "Cannot open Duty Support: game UI module is unavailable.";
                    return;
                }

                rapture->OpenDawnStory(PortaDecumanaContentId);
                lastNpcMenuRequestUtc = now;
                Status = "Opening the Duty Support selection menu...";
                log.Information("Requested the Duty Support menu for ContentFinderCondition {Id}.", PortaDecumanaContentId);
            }
            return;
        }

        var selectedIndex = agent->Data->ContentData.SelectedContentEntry;
        var entryCount = agent->Data->ContentData.ContentEntryCount;
        if (selectedIndex >= entryCount || selectedIndex >= 80)
        {
            Status = "Duty Support menu is loading its duty list...";
            return;
        }

        var selectedDutyId = agent->Data->ContentData.ContentEntries[selectedIndex].ContentFinderConditionId;
        if (selectedDutyId != PortaDecumanaContentId)
        {
            if (now - lastNpcMenuRequestUtc >= TimeSpan.FromSeconds(2))
            {
                var rapture = RaptureAtkModule.Instance();
                if (rapture == null)
                {
                    Status = "Cannot select The Porta Decumana: game UI module is unavailable.";
                    return;
                }

                rapture->OpenDawnStory(PortaDecumanaContentId);
                lastNpcMenuRequestUtc = now;
                Status = "Selecting The Porta Decumana in Duty Support...";
            }
            return;
        }

        if (now - lastNpcRegisterAttemptUtc < TimeSpan.FromSeconds(10))
            return;

        agent->RegisterForDuty();
        npcRegisterSubmitted = true;
        lastNpcRegisterAttemptUtc = now;
        Status = "Registered for The Porta Decumana — waiting for the Commence prompt.";
        log.Information("Submitted Duty Support registration for The Porta Decumana.");
    }

    private bool IsCommenceConfirmationVisible()
    {
        var addon = gameGui.GetAddonByName<AddonContentsFinderConfirm>("ContentsFinderConfirm", 1);
        return addon != null && addon->IsReady && addon->IsVisible && addon->CommenceButton != null;
    }

    private void MarkDutyCompleted(string source)
    {
        if (dutyCompleted)
            return;

        dutyCompleted = true;
        leaveAtUtc = DateTime.UtcNow.AddSeconds(ExitDelaySeconds);
        Status = AutoLeaveAfterDuty
            ? $"Duty complete — leaving in {ExitDelaySeconds}s."
            : "Duty complete — waiting for manual exit.";
        log.Information("Duty completion detected from {Source}.", source);
    }

    private void UpdatePostDuty(DateTime now)
    {
        if (activeMode == FarmingMode.PartyFinder && AutoCommendationEnabled && !commendation.VotedThisDuty && commendation.HasCandidates)
        {
            if (commendation.TryVote(out var voteMessage))
                log.Information("Automatic commendation confirmed: {Message}.", voteMessage);
            else if (!string.IsNullOrWhiteSpace(voteMessage))
                log.Debug("Automatic commendation status: {Message}.", voteMessage);
        }

        if (!AutoLeaveAfterDuty)
        {
            Status = "Duty complete — waiting for manual exit.";
            return;
        }

        if (leaveAtUtc == DateTime.MinValue)
            leaveAtUtc = now.AddSeconds(ExitDelaySeconds);

        if (now < leaveAtUtc)
        {
            var remaining = Math.Max(0, (int)Math.Ceiling((leaveAtUtc - now).TotalSeconds));
            Status = $"Duty complete — leaving in {remaining}s.";
            return;
        }

        if (condition[ConditionFlag.InCombat] || condition[ConditionFlag.WatchingCutscene])
        {
            Status = "Leave timer elapsed — waiting for combat/cutscene to finish.";
            return;
        }

        if (now - lastLeaveAttemptUtc < TimeSpan.FromSeconds(2))
            return;

        lastLeaveAttemptUtc = now;
        if (GameMain.ExecuteCommand(819))
        {
            Status = "Leave request sent — waiting for duty exit.";
            return;
        }

        Status = "Game did not accept the leave request — retrying.";
        log.Warning("GameMain.ExecuteCommand(819) failed; duty leave will be retried.");
    }

    private void QueuePortaDecumana(DateTime now)
    {
        var contentsFinder = ContentsFinder.Instance();
        if (contentsFinder == null)
        {
            lastQueueRequestUtc = now;
            Status = "Cannot queue: Duty Finder is not ready.";
            return;
        }

        contentsFinder->IsUnrestrictedParty = false;
        contentsFinder->IsExplorerMode = false;
        uint conditionId = PortaDecumanaContentId;
        contentsFinder->QueueInfo.QueueDuties(&conditionId, 1, 0);
        lastQueueRequestUtc = now;
        Status = "Duty Finder queue request sent for The Porta Decumana.";
        log.Information("Queued ContentFinderCondition {ConditionId} (The Porta Decumana).", PortaDecumanaContentId);
    }

    private void TryAcceptDutyPop(DateTime now)
    {
        if (commenceClicked || now - lastConfirmAttemptUtc < TimeSpan.FromMilliseconds(750))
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

        commenceClicked = true;
        if (activeMode == FarmingMode.NpcSupport)
            npcCommenceClickedAtUtc = now;
        Status = "Commence clicked — waiting to enter The Porta Decumana.";
        log.Information("Clicked the Duty Finder Commence button.");
    }

    private static bool ClickCommenceButton(AddonContentsFinderConfirm* addon, AtkComponentButton* button)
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
