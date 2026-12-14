using Dalamud.Configuration;

namespace PoeticsFactory;

internal enum FarmingMode { NpcSupport = 0, PartyFinder = 1 }
internal enum GearPurchaseStrategy { LevelingUpgrade = 0, Collection = 1 }

internal sealed class PluginConfiguration : IPluginConfiguration
{
    public int Version { get; set; } = 4;
    public FarmingMode SelectedFarmingMode { get; set; } = FarmingMode.NpcSupport;
    public bool AutoAcceptDutyPop { get; set; } = true;
    public bool AutoRefreshGearsetsWithStylist { get; set; } = false;
    public int RequeueDelaySeconds { get; set; } = 3;
    public bool AutoCommendationEnabled { get; set; } = true;
    public bool EntryMessageEnabled { get; set; } = true;
    public string EntryMessage { get; set; } = "よろしくお願いします！";
    public bool CompletionMessageEnabled { get; set; } = true;
    public string CompletionMessage { get; set; } = "ありがとうございました！お疲れ様でした！";
    public bool AutoLeaveAfterDuty { get; set; } = true;
    public int ExitDelaySeconds { get; set; } = 15;
    public int PoeticsPurchaseThreshold { get; set; } = 1900;
    public int PoeticsReserve { get; set; } = 0;
    public GearPurchaseStrategy GearStrategy { get; set; } = GearPurchaseStrategy.LevelingUpgrade;
    public int CommandDelaySeconds { get; set; } = 3;
    public string AfterGearUpgradeCommands { get; set; } = string.Empty;
    public string AfterWorkflowCompleteCommands { get; set; } = string.Empty;
    public bool RiskAcknowledged { get; set; }
}