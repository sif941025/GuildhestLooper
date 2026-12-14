using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Party;
using Dalamud.Game.Command;
using Dalamud.Game.DutyState;
using Dalamud.Game.Text;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace PoeticsFactory;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/pf";
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commandManager;
    private readonly IChatGui chatGui;
    private readonly IPluginLog log;
    private readonly IDutyState dutyState;
    private readonly IClientState clientState;
    private readonly WindowSystem windowSystem = new("PoeticsFactory");
    private readonly PluginConfiguration configuration;
    private readonly DependencyMonitor dependencies;
    private readonly StylistIntegration stylist;
    private readonly PoeticsBalanceReader poeticsBalance;
    private readonly DutyAutomationController automation;
    private readonly MainWindow mainWindow;
    private DateTime nextDependencyRefreshUtc = DateTime.MinValue;

    public string Name => "Poetics Factory";

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commandManager,
        IChatGui chatGui,
        IPluginLog log,
        ICondition condition,
        IGameGui gameGui,
        IClientState clientState,
        IDutyState dutyState,
        ISigScanner sigScanner,
        IObjectTable objectTable,
        ITargetManager targetManager,
        IPartyList partyList)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.chatGui = chatGui;
        this.log = log;
        this.clientState = clientState;
        this.dutyState = dutyState;

        configuration = pluginInterface.GetPluginConfig() as PluginConfiguration ?? new PluginConfiguration();
        configuration.PoeticsPurchaseThreshold = Math.Clamp(configuration.PoeticsPurchaseThreshold, 0, 2000);
        configuration.PoeticsReserve = Math.Clamp(configuration.PoeticsReserve, 0, 2000);
        configuration.RequeueDelaySeconds = Math.Clamp(configuration.RequeueDelaySeconds, 1, 120);
        configuration.ExitDelaySeconds = Math.Clamp(configuration.ExitDelaySeconds, 0, 300);
        configuration.CommandDelaySeconds = Math.Clamp(configuration.CommandDelaySeconds, 0, 120);

        if (configuration.Version < 2)
        {
            configuration.AutoLeaveAfterDuty = true;
            configuration.ExitDelaySeconds = 15;
        }

        if (configuration.Version < 4)
        {
            // v0.0.6 adds party message settings; keep existing farming and gear options intact.
            configuration.Version = 4;
            SaveConfiguration();
        }

        dependencies = new DependencyMonitor(pluginInterface, commandManager, log);
        dependencies.Refresh();
        stylist = new StylistIntegration(pluginInterface, commandManager, log);
        poeticsBalance = new PoeticsBalanceReader(log);
        var commendation = new AutoCommendation(sigScanner, partyList, objectTable, clientState, log, Print);
        automation = new DutyAutomationController(
            dependencies,
            configuration,
            condition,
            gameGui,
            objectTable,
            targetManager,
            clientState,
            log,
            commendation,
            stylist,
            partyList,
            SaveConfiguration);

        mainWindow = new MainWindow(configuration, dependencies, automation, poeticsBalance, stylist, SaveConfiguration);
        windowSystem.AddWindow(mainWindow);

        commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Poetics Factory: /pf, /pf status, /pf start npc, /pf start party, /pf stop, /pf help"
        });

        dutyState.DutyCompleted += OnDutyCompleted;
        pluginInterface.UiBuilder.Draw += DrawUI;
        pluginInterface.UiBuilder.OpenMainUi += OpenMainUi;
        pluginInterface.UiBuilder.OpenConfigUi += OpenMainUi;
        log.Information("Poetics Factory v0.0.7 loaded. NPC Duty Support, Party Duty Finder, Stylist integration, and live Poetics balance are available.");
    }

    private void DrawUI()
    {
        var now = DateTime.UtcNow;
        if (now >= nextDependencyRefreshUtc)
        {
            dependencies.Refresh();
            stylist.RefreshStatus();
            nextDependencyRefreshUtc = now.AddSeconds(3);
        }

        poeticsBalance.Update(clientState.IsLoggedIn);
        stylist.Update();
        dependencies.TickVnav();
        automation.Update();
        windowSystem.Draw();
    }

    private void OpenMainUi() => mainWindow.IsOpen = true;

    private void SaveConfiguration()
    {
        try
        {
            configuration.Version = 4;
            pluginInterface.SavePluginConfig(configuration);
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to save Poetics Factory configuration.");
            Print("[Poetics Factory] Could not save settings. See the Dalamud log.");
        }
    }

    private void OnCommand(string command, string args)
    {
        var parts = (args ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || parts[0].Equals("ui", StringComparison.OrdinalIgnoreCase))
        {
            OpenMainUi();
            return;
        }

        switch (parts[0].ToLowerInvariant())
        {
            case "help":
                Print("Commands: /pf | /pf status | /pf start npc | /pf start party | /pf stop");
                break;
            case "status":
                dependencies.Refresh();
                poeticsBalance.Update(clientState.IsLoggedIn, force: true);
                Print($"Poetics: {poeticsBalance.Display}; Automation: {automation.Status}; BossMod: {dependencies.BossModStatus}; vnavmesh: {dependencies.VnavStatus}; TextAdvance: {dependencies.TextAdvanceStatus}; Stylist: {stylist.Status}");
                break;
            case "start":
                if (parts.Length < 2 ||
                    (!parts[1].Equals("npc", StringComparison.OrdinalIgnoreCase) &&
                     !parts[1].Equals("party", StringComparison.OrdinalIgnoreCase)))
                {
                    Print("Usage: /pf start npc  OR  /pf start party");
                    return;
                }

                configuration.SelectedFarmingMode = parts[1].Equals("npc", StringComparison.OrdinalIgnoreCase)
                    ? FarmingMode.NpcSupport : FarmingMode.PartyFinder;
                SaveConfiguration();
                automation.Start(configuration.SelectedFarmingMode);
                OpenMainUi();
                break;
            case "stop":
                automation.Stop("Stopped by user.");
                Print("Automation stopped.");
                break;
            case "gear":
            case "exchange":
                OpenMainUi();
                break;
            default:
                Print("Unknown command. Use /pf help.");
                break;
        }
    }

    private void OnDutyCompleted(IDutyStateEventArgs args) => automation.OnDutyCompleted();

    private void Print(string message)
    {
        try
        {
            chatGui.Print(new XivChatEntry { Type = XivChatType.Echo, Message = message });
        }
        catch (Exception ex)
        {
            log.Debug(ex, "Could not print a Poetics Factory Echo message.");
        }
    }

    public void Dispose()
    {
        dutyState.DutyCompleted -= OnDutyCompleted;
        pluginInterface.UiBuilder.Draw -= DrawUI;
        pluginInterface.UiBuilder.OpenMainUi -= OpenMainUi;
        pluginInterface.UiBuilder.OpenConfigUi -= OpenMainUi;
        commandManager.RemoveHandler(CommandName);
        automation.Stop("Plugin unloaded.");
        dependencies.Dispose();
        log.Information("Poetics Factory unloaded.");
    }
}
