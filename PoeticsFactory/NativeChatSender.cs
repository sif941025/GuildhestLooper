using System.Text;
using Dalamud.Memory;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace PoeticsFactory;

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
            log.Warning("Party message was not sent because it exceeds the game's 500-byte chat limit.");
            return false;
        }

        Utf8String* nativeMessage = null;
        try
        {
            nativeMessage = Utf8String.FromSequence(bytes.NullTerminate());
            var uiModule = UIModule.Instance();
            if (uiModule == null || nativeMessage == null)
            {
                log.Warning("Party message was not sent because the game chat interface is unavailable.");
                return false;
            }

            uiModule->ProcessChatBoxEntry(nativeMessage);
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, "Failed to submit a party message to the game chat input.");
            return false;
        }
        finally
        {
            if (nativeMessage != null)
                nativeMessage->Dtor(true);
        }
    }
}
