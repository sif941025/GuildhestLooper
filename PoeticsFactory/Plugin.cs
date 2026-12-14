using Dalamud.Game.Command;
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
    private readonly WindowSystem windowSystem = new("PoeticsFactory");
    private readonly PluginConfiguration configuration;
    private readonly DependencyMonitor dependencies;
    private readonly MainWindow mainWindow;
    private DateTime nextDependencyRefreshUtc = DateTime.MinValue;

    public string Name => "Poetics Factory";

    public Plugin(IDalamudPluginInterface pluginInterface, ICommandManager commandManager, IChatGui chatGui, IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.commandManager = commandManager;
        this.chatGui = chatGui;
        this.log = log;

        configuration = pluginInterface.GetPluginConfig() as PluginConfiguration ?? new PluginConfiguration();
        configuration.PoeticsPurchaseThreshold = Math.Clamp(configuration.PoeticsPurchaseThreshold, 0, 2000);
        configuration.PoeticsReserve = Math.Clamp(configuration.PoeticsReserve, 0, 2000);
        configuration.RequeueDelaySeconds = Math.Clamp(configuration.RequeueDelaySeconds, 1, 120);
        configuration.CommandDelaySeconds = Math.Clamp(configuration.CommandDelaySeconds, 0, 120);

        dependencies = new DependencyMonitor(pluginInterface, commandManager, log);
        dependencies.Refresh();
        mainWindow = new MainWindow(configuration, dependencies, SaveConfiguration);
        windowSystem.AddWindow(mainWindow);

        commandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Poetics Factory: /pf, /pf status, /pf start npc, /pf start party, /pf stop, /pf help"
        });

        pluginInterface.UiBuilder.Draw += DrawUI;
        pluginInterface.UiBuilder.OpenMainUi += OpenMainUi;
        pluginInterface.UiBuilder.OpenConfigUi += OpenMainUi;
        log.Information("Poetics Factory v0.0.1 loaded. This is a setup build; duty automation is not active.");
    }

    private void DrawUI()
    {
        var now = DateTime.UtcNow;
        if (now >= nextDependencyRefreshUtc)
        {
            dependencies.Refresh();
            nextDependencyRefreshUtc = now.AddSeconds(3);
        }
        windowSystem.Draw();
    }

    private void OpenMainUi() => mainWindow.IsOpen = true;

    private void SaveConfiguration()
    {
        try { pluginInterface.SavePluginConfig(configuration); }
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
                Print($"v0.0.1 setup build — BossMod: {dependencies.BossModStatus}; vnavmesh: {dependencies.VnavStatus}; TextAdvance: {dependencies.TextAdvanceStatus}");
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
                Print($"Selected {(configuration.SelectedFarmingMode == FarmingMode.NpcSupport ? "NPC Support" : "Party Finder")} mode. v0.0.1 does not start duty automation yet.");
                OpenMainUi();
                break;
            case "stop":
                Print("No farming workflow is active in v0.0.1. Nothing needs to be stopped.");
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

    private void Print(string message)
    {
        try { chatGui.Print(new XivChatEntry { Type = XivChatType.Echo, Message = message }); }
        catch (Exception ex) { log.Debug(ex, "Could not print a Poetics Factory Echo message."); }
    }

    public void Dispose()
    {
        pluginInterface.UiBuilder.Draw -= DrawUI;
        pluginInterface.UiBuilder.OpenMainUi -= OpenMainUi;
        pluginInterface.UiBuilder.OpenConfigUi -= OpenMainUi;
        commandManager.RemoveHandler(CommandName);
        dependencies.Dispose();
        log.Information("Poetics Factory unloaded.");
    }
}
