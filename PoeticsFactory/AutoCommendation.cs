using Dalamud.Game.ClientState.Party;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace PoeticsFactory;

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
    private DateTime pendingVoteAtUtc = DateTime.MinValue;
    private ulong pendingVoteContentId;
    private string pendingVoteName = string.Empty;

    public bool VotedThisDuty { get; private set; }
    public string Status { get; private set; } = "Waiting for duty results";

    public bool HasCandidates
    {
        get
        {
            if (VotedThisDuty || getCandidates == null)
                return false;

            try { return GetCandidateIds().Count > 0; }
            catch (Exception ex)
            {
                log.Debug(ex, "Could not query commendation candidates.");
                return false;
            }
        }
    }

    public AutoCommendation(ISigScanner sigScanner, IPartyList partyList, IObjectTable objectTable,
        IClientState clientState, IPluginLog log, Action<string> echoMessage)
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
            Status = "Role-based auto-commendation is ready";
        }
        else
        {
            vote = null;
            getCandidates = null;
            Status = "Game commendation functions unavailable; auto-commendation disabled";
            log.Warning("Could not resolve the game's commendation functions. Auto-commendation is disabled for safety.");
        }
    }

    public void ResetDuty()
    {
        VotedThisDuty = false;
        pendingVoteContentId = 0;
        pendingVoteName = string.Empty;
        pendingVoteAtUtc = DateTime.MinValue;
        nextAttemptUtc = DateTime.MinValue;
        Status = "Waiting for duty results";
    }

    public bool TryVote(out string message)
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
            Status = "Commendation functions unavailable; skipping";
            message = Status;
            return false;
        }

        var now = DateTime.UtcNow;
        var candidates = GetCandidateIds();

        if (pendingVoteContentId != 0)
        {
            if (!candidates.Contains(pendingVoteContentId))
            {
                VotedThisDuty = true;
                Status = $"Commendation given to: {pendingVoteName}";
                message = pendingVoteName;
                log.Information("Automatic commendation confirmed for {Name}.", pendingVoteName);
                try { echoMessage($"[Poetics Factory] Commendation given to: {pendingVoteName}"); }
                catch (Exception ex) { log.Debug(ex, "Could not print the commendation result."); }
                return true;
            }

            if (now - pendingVoteAtUtc < TimeSpan.FromSeconds(8))
            {
                Status = "Commendation submitted; waiting for game confirmation";
                message = Status;
                return false;
            }

            pendingVoteContentId = 0;
            pendingVoteName = string.Empty;
            pendingVoteAtUtc = DateTime.MinValue;
        }

        if (now < nextAttemptUtc)
            return false;

        nextAttemptUtc = now.AddMilliseconds(700);
        candidates = GetCandidateIds();
        if (candidates.Count == 0)
        {
            Status = "Waiting for eligible commendation candidates";
            message = Status;
            return false;
        }

        var playerState = PlayerState.Instance();
        var localContentId = playerState != null && playerState->IsLoaded ? playerState->ContentId : 0UL;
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

        var selected = SelectRoleBasedTarget(eligible, out var reason);
        if (selected == null)
        {
            Status = "Could not select an eligible party member";
            message = Status;
            return false;
        }

        _ = vote(selected.ContentId);
        pendingVoteContentId = selected.ContentId;
        pendingVoteName = selected.Name.TextValue;
        pendingVoteAtUtc = now;
        Status = $"Commendation submitted to {pendingVoteName} ({reason})";
        message = Status;
        log.Information("Submitted role-based commendation to {Name}; selection: {Reason}.", pendingVoteName, reason);
        return false;
    }

    private List<ulong> GetCandidateIds()
    {
        if (getCandidates == null)
            return [];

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

    private IPartyMember? SelectRoleBasedTarget(List<IPartyMember> candidates, out string reason)
    {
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
                    1 => "Tank preference",
                    2 => "DPS preference",
                    4 => "Healer preference",
                    _ => "Role preference",
                };
                return roleCandidates[Random.Shared.Next(roleCandidates.Count)];
            }
        }

        reason = "Random eligible fallback";
        return candidates[Random.Shared.Next(candidates.Count)];
    }
}
