using System.Collections.Concurrent;

using MainCore.Features.TransferResource;

namespace MainCore.Services;

/// <summary>
/// Remembers the shipments that are still on their way, so a village is not filled twice.
/// Kept in memory only: shipments sent before a restart are not known.
/// </summary>
[RegisterSingleton<TransferTracker>]
public sealed class TransferTracker
{
    private readonly ConcurrentDictionary<VillageId, List<(DateTime Arrival, ResourceAmount Amount)>> _shipments = [];

    public void Add(VillageId to, DateTime arrival, ResourceAmount amount)
    {
        var shipments = _shipments.GetOrAdd(to, _ => []);
        lock (shipments) shipments.Add((arrival, amount));
    }

    public ResourceAmount GetIncoming(VillageId villageId)
    {
        if (!_shipments.TryGetValue(villageId, out var shipments)) return default;
        lock (shipments)
        {
            shipments.RemoveAll(x => x.Arrival <= DateTime.Now);
            return shipments.Aggregate(default(ResourceAmount), (sum, x) => sum + x.Amount);
        }
    }
}
