using System.Collections.Concurrent;

namespace MainCore.Features.StartFarmList;

/// <param name="Report">Address of the last report: another one means that another raid came back. Empty before the first raid.</param>
/// <param name="Bounty">What the last raid brought, or -1 when unknown.</param>
public sealed record FarmTarget(int SlotId, string Name, bool IsActive, bool IsChecked, bool IsUnderWay, bool HasLosses, string Report, int Bounty);

public enum FarmChoice
{
    Raid,
    UnderWay,
    Rest,
    SwitchOff,
}

/// <param name="MinBounty">A target that brought less rests for a while.</param>
public sealed record FarmRules(int MinBounty, TimeSpan Rest)
{
    public FarmChoice Choose(FarmTarget target, FarmMemory memory, DateTime now)
    {
        if (target.IsUnderWay) return FarmChoice.UnderWay;
        if (target.Report == "") return FarmChoice.Raid;
        // Someone who switches it on again in the game wants to try once more
        if (target.HasLosses) return memory.IsHandled(target.SlotId, target.Report) ? FarmChoice.Raid : FarmChoice.SwitchOff;
        if (target.Bounty < 0 || target.Bounty >= MinBounty) return FarmChoice.Raid;
        return now - memory.FirstSeen(target.SlotId, target.Report, now) < Rest ? FarmChoice.Rest : FarmChoice.Raid;
    }
}

/// <summary>Remembers when a poor report was seen first. It starts again with the app.</summary>
[RegisterSingleton<FarmMemory>]
public sealed class FarmMemory
{
    private readonly ConcurrentDictionary<int, (string Report, DateTime Seen)> _reports = [];

    private readonly ConcurrentDictionary<int, string> _handled = [];

    public bool IsHandled(int slotId, string report) => _handled.GetValueOrDefault(slotId) == report;

    public void SetHandled(int slotId, string report) => _handled[slotId] = report;

    public DateTime FirstSeen(int slotId, string report, DateTime now)
        => _reports.AddOrUpdate(slotId, _ => (report, now), (_, old) => old.Report == report ? old : (report, now)).Seen;
}
