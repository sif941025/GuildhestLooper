using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace PoeticsFactory;

internal sealed class MainWindow : Window
{
    private static readonly Vector4 AccentColor = new(0.48f, 0.72f, 1.00f, 1f);
    private static readonly Vector4 GoodColor = new(0.35f, 0.86f, 0.52f, 1f);
    private static readonly Vector4 WarningColor = new(1.00f, 0.66f, 0.25f, 1f);
    private static readonly Vector4 MutedColor = new(0.62f, 0.66f, 0.73f, 1f);

    private readonly PluginConfiguration configuration;
    private readonly DependencyMonitor dependencies;
    private readonly DutyAutomationController automation;
    private readonly PoeticsBalanceReader poeticsBalance;
    private readonly StylistIntegration stylist;
    private readonly Action saveConfiguration;

    public MainWindow(
        PluginConfiguration configuration,
        DependencyMonitor dependencies,
        DutyAutomationController automation,
        PoeticsBalanceReader poeticsBalance,
        StylistIntegration stylist,
        Action saveConfiguration)
        : base("Poetics Factory")
    {
        this.configuration = configuration;
        this.dependencies = dependencies;
        this.automation = automation;
        this.poeticsBalance = poeticsBalance;
        this.stylist = stylist;
        this.saveConfiguration = saveConfiguration;
        Size = new Vector2(760, 760);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        DrawHeader();
        DrawPoeticsPanel();
        DrawRuntimePanel();
        DrawDependencyPanel();

        if (ImGui.BeginTabBar("##PoeticsFactoryTabs"))
        {
            if (ImGui.BeginTabItem("Overview")) { DrawOverviewTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Farming")) { DrawFarmingTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Gear")) { DrawGearTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Exchange")) { DrawExchangeTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("Commands")) { DrawCommandsTab(); ImGui.EndTabItem(); }
            ImGui.EndTabBar();
        }

        ImGui.Separator();
        ImGui.TextDisabled("Poetics Factory  •  /pf  •  Settings are saved automatically.");
    }

    private void DrawHeader()
    {
        ImGui.TextColored(AccentColor, "POETICS FACTORY");
        ImGui.SameLine();
        ImGui.TextDisabled("v0.0.6  |  TESTING");
        ImGui.Text("Tomestone farming and exchange manager");
        ImGui.Separator();
    }

    private void DrawPoeticsPanel()
    {
        ImGui.BeginChild("##PoeticsBalance", new Vector2(0, 64), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.TextDisabled("CURRENT ALLAGAN TOMESTONES OF POETICS");
        var current = poeticsBalance.Current;
        ImGui.TextColored(AccentColor, current.HasValue
            ? current.Value.ToString("N0", CultureInfo.InvariantCulture) + " / 2,000"
            : "Unavailable");
        ImGui.EndChild();
    }

    private void DrawRuntimePanel()
    {
        ImGui.BeginChild("##RuntimePanel", new Vector2(0, 100), true);
        ImGui.TextColored(automation.IsRunning ? GoodColor : MutedColor,
            automation.IsRunning ? "AUTOMATION ACTIVE" : "AUTOMATION STOPPED");
        ImGui.SameLine();
        if (automation.IsRunning)
        {
            if (ImGui.Button("Stop automation", new Vector2(160, 30)))
                automation.Stop("Stopped by user.");
        }
        else if (ImGui.Button("Start selected mode", new Vector2(160, 30)))
        {
            automation.Start(configuration.SelectedFarmingMode);
        }
        ImGui.TextWrapped(automation.Status);
        ImGui.EndChild();
    }

    private void DrawDependencyPanel()
    {
        var spacing = ImGui.GetStyle().ItemSpacing.X;
        var cardWidth = Math.Max(120f, (ImGui.GetContentRegionAvail().X - spacing) / 2f);
        DrawDependencyCard("##BossModCard", cardWidth, "BOSSMOD — COMBAT", dependencies.BossModReady, dependencies.BossModStatus);
        ImGui.SameLine();
        DrawDependencyCard("##VnavCard", 0, "VNAVMESH — NAVIGATION", dependencies.VnavReady, dependencies.VnavStatus);

        ImGui.BeginChild("##TextAdvanceCard", new Vector2(0, 66), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.TextDisabled("TEXTADVANCE — DIALOGUE");
        ImGui.TextColored(dependencies.TextAdvanceReady ? GoodColor : WarningColor,
            dependencies.TextAdvanceReady ? "COMMAND AVAILABLE" : "UNAVAILABLE");
        ImGui.TextWrapped(dependencies.TextAdvanceStatus);
        ImGui.EndChild();

        if (!dependencies.AutomationDependenciesReady)
        {
            ImGui.Spacing();
            ImGui.TextColored(WarningColor, "Required dependency notice");
            ImGui.TextWrapped("BossMod/VBM, vnavmesh and TextAdvance must be installed, enabled, and loaded before starting the automation loop.");
        }
    }

    private static void DrawDependencyCard(string id, float width, string title, bool ready, string status)
    {
        ImGui.BeginChild(id, new Vector2(width, 82), true, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        ImGui.TextDisabled(title);
        ImGui.TextColored(ready ? GoodColor : WarningColor, ready ? "READY" : "UNAVAILABLE");
        ImGui.TextWrapped(status);
        ImGui.EndChild();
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
        DrawSection("At a glance", "Current character currency and automation settings.");
        DrawInfoRow("Current Poetics", poeticsBalance.Display);
        DrawInfoRow("Farming mode", configuration.SelectedFarmingMode == FarmingMode.NpcSupport ? "NPC Duty Support" : "Party Duty Finder");
        DrawInfoRow("Purchase trigger", configuration.PoeticsPurchaseThreshold.ToString("N0", CultureInfo.InvariantCulture) + " / 2,000");
        DrawInfoRow("Poetics reserve", configuration.PoeticsReserve.ToString("N0", CultureInfo.InvariantCulture));
        DrawInfoRow("Gear strategy", configuration.GearStrategy == GearPurchaseStrategy.LevelingUpgrade ? "Leveling upgrade" : "Collection");

        ImGui.Spacing();
        DrawSection("Automation risk notice", "Third-party automation can carry account and service-rule risks.");
        ImGui.TextWrapped("Poetics Factory is an unofficial third-party plugin. Automated gameplay may violate the game's rules or policies and may result in penalties. Use it only if you understand and accept these risks.");
        var acknowledged = configuration.RiskAcknowledged;
        if (ImGui.Checkbox("I understand the risks and accept responsibility for my use", ref acknowledged))
        {
            configuration.RiskAcknowledged = acknowledged;
            saveConfiguration();
        }
    }

    private static void DrawInfoRow(string label, string value)
    {
        ImGui.TextDisabled(label);
        ImGui.SameLine(190);
        ImGui.Text(value);
    }

    private void DrawFarmingTab()
    {
        ImGui.Spacing();
        DrawSection("Farming mode", "Choose how to farm The Porta Decumana.");
        if (ImGui.RadioButton("NPC Duty Support", configuration.SelectedFarmingMode == FarmingMode.NpcSupport))
        {
            configuration.SelectedFarmingMode = FarmingMode.NpcSupport;
            saveConfiguration();
        }
        ImGui.SameLine();
        if (ImGui.RadioButton("Party Duty Finder", configuration.SelectedFarmingMode == FarmingMode.PartyFinder))
        {
            configuration.SelectedFarmingMode = FarmingMode.PartyFinder;
            saveConfiguration();
        }

        ImGui.Spacing();
        DrawSection("Shared farming settings", "These options apply to both NPC Duty Support and Party Duty Finder.");
        var autoAccept = automation.AutoAcceptDutyPop;
        if (ImGui.Checkbox("Automatically accept the Duty Finder confirmation", ref autoAccept))
            automation.AutoAcceptDutyPop = autoAccept;

        var autoCommendation = automation.AutoCommendationEnabled;
        if (ImGui.Checkbox("Automatically commend a party member by role", ref autoCommendation))
            automation.AutoCommendationEnabled = autoCommendation;
        ImGui.TextDisabled(automation.CommendationStatus);

        var autoLeave = automation.AutoLeaveAfterDuty;
        if (ImGui.Checkbox("Automatically leave after duty completion", ref autoLeave))
            automation.AutoLeaveAfterDuty = autoLeave;

        var exitDelay = automation.ExitDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Leave delay (seconds)", ref exitDelay))
            automation.ExitDelaySeconds = exitDelay;
        ImGui.TextDisabled("The countdown begins after the game reports duty completion.");

        var requeueDelay = automation.RequeueDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Re-queue delay (seconds)", ref requeueDelay))
            automation.RequeueDelaySeconds = requeueDelay;
        ImGui.TextDisabled("Minimum 1 second · Maximum 120 seconds.");

        ImGui.Spacing();
        DrawSection("NPC Duty Support", "Uses the in-game Duty Support menu to register The Porta Decumana with its fixed NPC party.");
        ImGui.TextWrapped("You must be outside a duty and not grouped with other players. The plugin opens the Duty Support list, selects The Porta Decumana, registers for duty, and handles the Commence prompt.");
        ImGui.TextDisabled("Automatic commendation is only applicable to Party Duty Finder runs.");

        ImGui.Spacing();
        DrawSection("Boss approach sequence", "The plugin waits for every player in the party to leave cutscenes before moving.");
        ImGui.TextWrapped("BossMod movement and actions stay paused while party cutscenes are active. VNAV then approaches the current Boss to a hitbox-safe range. Only after VNAV stops does BossMod regain movement and combat actions. The same gate runs again for a new Boss phase or another party cutscene.");

        ImGui.Spacing();
        DrawSection("Party messages", "Optional player-party messages, using the same greeting presets as Guildhest Looper. Sent after the party cutscenes have ended.");
        var entryEnabled = automation.EntryMessageEnabled;
        if (ImGui.Checkbox("Send a greeting when entering a duty", ref entryEnabled))
            automation.EntryMessageEnabled = entryEnabled;
        var entryMessage = automation.EntryMessage;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("Entry message", ref entryMessage, 256))
            automation.EntryMessage = entryMessage;

        var completionEnabled = automation.CompletionMessageEnabled;
        if (ImGui.Checkbox("Send a thank-you message when the duty completes", ref completionEnabled))
            automation.CompletionMessageEnabled = completionEnabled;
        var completionMessage = automation.CompletionMessage;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputText("Completion message", ref completionMessage, 256))
            automation.CompletionMessage = completionMessage;

        if (ImGui.Button("Apply English"))
        {
            automation.EntryMessage = "Hello! Thanks in advance!";
            automation.CompletionMessage = "Thanks for the run! Good game, everyone!";
        }
        ImGui.SameLine();
        if (ImGui.Button("Apply Japanese"))
        {
            automation.EntryMessage = "よろしくお願いします！";
            automation.CompletionMessage = "ありがとうございました！お疲れ様でした！";
        }
        ImGui.TextDisabled("Messages are sent to party chat with a randomized 1–3 second entry delay.");
    }

    private void DrawGearTab()
    {
        ImGui.Spacing();
        DrawSection("Poetics management", "The default purchase trigger is 1,900 to reduce the chance of reaching the 2,000 cap.");
        ImGui.TextDisabled("Current balance: " + poeticsBalance.Display);

        var threshold = configuration.PoeticsPurchaseThreshold;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Start purchase at Poetics", ref threshold))
        {
            configuration.PoeticsPurchaseThreshold = Math.Clamp(threshold, 0, 2000);
            saveConfiguration();
        }

        var reserve = configuration.PoeticsReserve;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Keep this many Poetics in reserve", ref reserve))
        {
            configuration.PoeticsReserve = Math.Clamp(reserve, 0, 2000);
            saveConfiguration();
        }

        ImGui.Spacing();
        DrawSection("Purchase strategy", "The selected strategy is saved independently from the currency threshold.");
        if (ImGui.RadioButton("Leveling upgrade — buy only gear that improves the current job", configuration.GearStrategy == GearPurchaseStrategy.LevelingUpgrade))
        {
            configuration.GearStrategy = GearPurchaseStrategy.LevelingUpgrade;
            saveConfiguration();
        }
        if (ImGui.RadioButton("Collection — follow the per-job, per-tier slot selection table", configuration.GearStrategy == GearPurchaseStrategy.Collection))
        {
            configuration.GearStrategy = GearPurchaseStrategy.Collection;
            saveConfiguration();
        }
        ImGui.Spacing();
        ImGui.TextDisabled("Poetics vendor purchases and NPC exchange routes are not implemented yet. Stylist can refresh existing gearsets from items already available in your inventory.");

        ImGui.Spacing();
        DrawSection("Stylist integration", "Optional gear manager integration with NightmareXIV Stylist.");
        var autoStylist = configuration.AutoRefreshGearsetsWithStylist;
        if (ImGui.Checkbox("Update all gearsets with Stylist before starting a farming loop", ref autoStylist))
        {
            configuration.AutoRefreshGearsetsWithStylist = autoStylist;
            saveConfiguration();
        }
        ImGui.TextWrapped(stylist.Status);
        ImGui.BeginDisabled(!stylist.IsAvailable || stylist.IsUpdatePending || automation.IsRunning);
        if (ImGui.Button("Update all gearsets now", new Vector2(220, 28)))
        {
            if (!stylist.TryBeginUpdateAll(out var message))
                ImGui.SetTooltip(message);
        }
        ImGui.EndDisabled();
        ImGui.TextDisabled("Stylist controls its own item selection and re-equipping preferences. This integration only requests /stylist all and waits for its IsBusy IPC.");
    }

    private void DrawExchangeTab()
    {
        ImGui.Spacing();
        DrawSection("Exchange profiles", "Built-in vendor presets and player-created NPC exchange routes.");
        ImGui.TextWrapped("Planned: record a Territory and vnavmesh approach point, select an NPC by its internal data ID, then add multiple Item IDs with target quantities and currency costs.");
        ImGui.BulletText("Built-in tomestone vendor profiles for each expansion tier.");
        ImGui.BulletText("Custom NPC profiles for special materials, including relic-weapon materials.");
        ImGui.BulletText("Inventory-aware purchase quantities and duplicate prevention.");
        ImGui.BulletText("Bounded navigation, NPC interaction and exchange-state verification.");
        ImGui.Spacing();
        ImGui.TextColored(WarningColor, "Not implemented in v0.0.6");
        ImGui.TextWrapped("This build does not navigate to vendors, interact with NPCs, open exchange windows or purchase items.");
    }

    private void DrawCommandsTab()
    {
        ImGui.Spacing();
        DrawSection("Custom command hooks", "Commands are user-defined; Poetics Factory does not include AutoDuty-specific integrations.");
        ImGui.Text("After gear upgrade");
        var gearCommands = configuration.AfterGearUpgradeCommands;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputTextMultiline("##AfterGearCommands", ref gearCommands, 4096, new Vector2(-1, 90)))
        {
            configuration.AfterGearUpgradeCommands = gearCommands;
            saveConfiguration();
        }
        ImGui.TextDisabled("Enter one command per line. Commands will be dispatched in order in a later workflow build.");

        ImGui.Spacing();
        ImGui.Text("After the entire workflow completes");
        var completionCommands = configuration.AfterWorkflowCompleteCommands;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.InputTextMultiline("##AfterWorkflowCommands", ref completionCommands, 4096, new Vector2(-1, 90)))
        {
            configuration.AfterWorkflowCompleteCommands = completionCommands;
            saveConfiguration();
        }
        var delay = configuration.CommandDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Delay before running commands (seconds)", ref delay))
        {
            configuration.CommandDelaySeconds = Math.Clamp(delay, 0, 120);
            saveConfiguration();
        }
        ImGui.TextDisabled("Command execution will be enabled when the workflow hand-off module is implemented.");
    }
}
