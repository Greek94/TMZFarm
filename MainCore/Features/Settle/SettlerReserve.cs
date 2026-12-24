using System.Collections.Concurrent;

namespace MainCore.Features.Settle;

/// <summary>Villages that save for their next settler. Other tasks leave the resources there alone.</summary>
[RegisterSingleton<SettlerReserve>]
public sealed class SettlerReserve
{
    /// <summary>Longer than the time between two looks at the settlers. It ends by itself when nobody looks any more.</summary>
    public static readonly TimeSpan Duration = TimeSpan.FromMinutes(45);

    private readonly ConcurrentDictionary<int, DateTime> _villages = [];

    public void Start(VillageId villageId, DateTime now) => _villages[villageId.Value] = now + Duration;

    public void End(VillageId villageId) => _villages.TryRemove(villageId.Value, out _);

    public bool IsSaving(VillageId villageId, DateTime now) => _villages.TryGetValue(villageId.Value, out var end) && now < end;

    /// <returns>When to try again, or null when the village may spend.</returns>
    public Result? Hold(VillageId villageId, ILogger logger)
    {
        if (!IsSaving(villageId, DateTime.Now)) return null;
        logger.Information("This village saves its resources for a settler");
        return ReSchedule.Error(DateTime.Now.AddMinutes(Random.Shared.Next(15, 30)));
    }
}
