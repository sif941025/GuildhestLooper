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
    private readonly Action saveConfiguration;

    public MainWindow(PluginConfiguration configuration, DependencyMonitor dependencies, Action saveConfiguration)
        : base("Poetics Factory")
    {
        this.configuration = configuration;
        this.dependencies = dependencies;
        this.saveConfiguration = saveConfiguration;
        Size = new Vector2(760, 760);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        DrawHeader();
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
        ImGui.TextDisabled("Poetics Factory  •  /pf  •  Settings are saved to the Dalamud plugin profile.");
    }

    private void DrawHeader()
    {
        ImGui.TextColored(AccentColor, "POETICS FACTORY");
        ImGui.SameLine();
        ImGui.TextDisabled("v0.0.1  |  TESTING");
        ImGui.Text("詩學製造機  ·  Tomestone farming and exchange manager");
        ImGui.Separator();
    }

    private void DrawRuntimePanel()
    {
        ImGui.BeginChild("##RuntimePanel", new Vector2(0, 88), true);
        ImGui.TextColored(WarningColor, "FOUNDATION BUILD — AUTOMATION NOT ACTIVE");
        ImGui.TextWrapped("This first build provides the shared UI, saved settings, dependency checks and command entry point. Duty farming, NPC exchange and gear operations are not executed yet.");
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

        if (!dependencies.BossModReady || !dependencies.VnavReady || !dependencies.TextAdvanceReady)
        {
            ImGui.Spacing();
            ImGui.TextColored(WarningColor, "Required dependency notice");
            ImGui.TextWrapped("BossMod/VBM, vnavmesh and TextAdvance are the planned required runtime dependencies. Install, enable and load them before testing the corresponding automation modules.");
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
        DrawSection("At a glance", "Current project settings and required components.");
        DrawInfoRow("Farming mode", configuration.SelectedFarmingMode == FarmingMode.NpcSupport ? "NPC Duty Support" : "Party Duty Finder");
        DrawInfoRow("Poetics trigger", $"{configuration.PoeticsPurchaseThreshold:N0} / 2,000");
        DrawInfoRow("Poetics reserve", configuration.PoeticsReserve.ToString("N0"));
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
        DrawSection("Farming mode", "Choose which duty-entry model the future farming engine should use.");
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
        DrawSection("Duty cycle settings", "These settings are saved now; the duty-cycle engine is not part of v0.0.1.");
        var autoAccept = configuration.AutoAcceptDutyPop;
        if (ImGui.Checkbox("Automatically accept Duty Finder confirmation", ref autoAccept))
        {
            configuration.AutoAcceptDutyPop = autoAccept;
            saveConfiguration();
        }
        var delay = configuration.RequeueDelaySeconds;
        ImGui.SetNextItemWidth(180);
        if (ImGui.InputInt("Re-queue delay after duty (seconds)", ref delay))
        {
            configuration.RequeueDelaySeconds = Math.Clamp(delay, 1, 120);
            saveConfiguration();
        }
        ImGui.TextDisabled("Minimum 1 second · Maximum 120 seconds.");

        ImGui.Spacing();
        DrawSection("Automatic commendation", "Keep role-based selection only; no player-priority list or player-name targeting.");
        var autoCommendation = configuration.AutoCommendationEnabled;
        if (ImGui.Checkbox("Enable role-based automatic commendation", ref autoCommendation))
        {
            configuration.AutoCommendationEnabled = autoCommendation;
            saveConfiguration();
        }
        ImGui.TextDisabled("The party-duty integration will select an eligible player by role, then fall back to another eligible party member. Voting is not executed in v0.0.1.");
    }

    private void DrawGearTab()
    {
        ImGui.Spacing();
        DrawSection("Poetics management", "The default purchase trigger is 1,900 to reduce the chance of reaching the 2,000 cap.");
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
        ImGui.TextDisabled("Collection tables, inventory/Armoury Chest duplicate checks, ring quantity rules and equipment comparison will be added in later test builds.");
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
        ImGui.TextColored(WarningColor, "Not implemented in v0.0.1");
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
        ImGui.TextDisabled("Commands are not executed by the v0.0.1 setup build.");
    }
}
