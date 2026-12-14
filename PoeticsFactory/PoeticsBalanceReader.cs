using System.Globalization;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace PoeticsFactory;

internal sealed class PoeticsBalanceReader
{
    private const uint PoeticsItemId = 28;
    private readonly IPluginLog log;
    private DateTime nextReadUtc = DateTime.MinValue;
    private bool loggedFailure;

    public uint? Current { get; private set; }

    public PoeticsBalanceReader(IPluginLog log) => this.log = log;

    public unsafe void Update(bool isLoggedIn, bool force = false)
    {
        var now = DateTime.UtcNow;
        if (!force && now < nextReadUtc) return;
        nextReadUtc = now.AddMilliseconds(750);

        if (!isLoggedIn)
        {
            Current = null;
            return;
        }

        try
        {
            var manager = InventoryManager.Instance();
            if (manager == null)
            {
                Current = null;
                return;
            }

            // Poetics is stored as an inventory currency item. Read it through InventoryManager;
            // CurrencyManager.GetItemCount does not return the live Poetics balance here.
            var count = manager->GetInventoryItemCount(PoeticsItemId, false, false, false);
            Current = (uint)Math.Max(0, count);
            loggedFailure = false;
        }
        catch (Exception ex)
        {
            Current = null;
            if (!loggedFailure)
            {
                log.Warning(ex, "Could not read the current Poetics balance.");
                loggedFailure = true;
            }
        }
    }

    public string Display => Current.HasValue
        ? $"{Current.Value.ToString("N0", CultureInfo.InvariantCulture)} / 2,000"
        : "Unavailable";
}