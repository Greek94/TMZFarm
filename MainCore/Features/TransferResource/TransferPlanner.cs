namespace MainCore.Features.TransferResource;

public readonly record struct ResourceAmount(long Wood, long Clay, long Iron, long Crop)
{
    public long Total => Wood + Clay + Iron + Crop;

    public long this[int kind] => kind switch { 0 => Wood, 1 => Clay, 2 => Iron, _ => Crop };

    public static ResourceAmount operator +(ResourceAmount a, ResourceAmount b) => a.Zip(b, (x, y) => x + y);

    /// <summary>Never below zero.</summary>
    public static ResourceAmount operator -(ResourceAmount a, ResourceAmount b) => a.Zip(b, (x, y) => Math.Max(0, x - y));

    public ResourceAmount Min(ResourceAmount other) => Zip(other, Math.Min);

    public ResourceAmount Select(Func<long, long> map) => new(map(Wood), map(Clay), map(Iron), map(Crop));

    private ResourceAmount Zip(ResourceAmount other, Func<long, long, long> map)
        => new(map(Wood, other.Wood), map(Clay, other.Clay), map(Iron, other.Iron), map(Crop, other.Crop));

    public override string ToString() => $"{Wood} - {Clay} - {Iron} - {Crop}";
}

public sealed record TransferVillage(VillageId Id, string Name, int X, int Y, TransferRoleEnums Role)
{
    public int KeepWarehouse { get; init; }
    public int KeepGranary { get; init; }
    public int FillWarehouse { get; init; }
    public int FillGranary { get; init; }

    public long Warehouse { get; init; }
    public long Granary { get; init; }
    public ResourceAmount Stock { get; init; }

    /// <summary>On the way to this village.</summary>
    public ResourceAmount Incoming { get; init; }

    public ResourceAmount Capacity => new(Warehouse, Warehouse, Warehouse, Granary);
}

public sealed record Shipment(TransferVillage From, TransferVillage To, ResourceAmount Amount);

/// <summary>Decides who sends what to whom. No browser here.</summary>
public static class TransferPlanner
{
    /// <summary>Smaller shipments are not worth a merchant trip.</summary>
    public const long MinSend = 500;

    private const long Step = 100;

    /// <summary>The shipment for one supplier to the emptiest receiver with room, or null when there is nothing worth sending.</summary>
    public static Shipment? Supply(TransferVillage supplier, IEnumerable<TransferVillage> receivers, long carry)
    {
        var surplus = supplier.Stock - Percent(supplier, supplier.KeepWarehouse, supplier.KeepGranary);

        return receivers
            .Where(x => x.Id != supplier.Id && x.Warehouse > 0 && x.Granary > 0)
            .OrderBy(Fullness)
            .Select(x => (To: x, Amount: Fit(surplus.Min(Room(x)), carry)))
            .Where(x => x.Amount is not null)
            .Select(x => new Shipment(supplier, x.To, x.Amount!.Value))
            .FirstOrDefault();
    }

    /// <summary>
    /// Each resource is compared on its own, in percent of the storage. It moves from a village above the average to one
    /// below when they differ by more than the threshold, and never past the average on either side. One shipment per giver.
    /// </summary>
    public static List<Shipment> Balance(IEnumerable<TransferVillage> group, int thresholdPercent, bool includeCrop)
    {
        var villages = group.Where(x => x.Warehouse > 0 && x.Granary > 0).ToList();
        var shipments = new List<Shipment>();
        if (villages.Count < 2) return shipments;

        var kinds = Enumerable.Range(0, includeCrop ? 4 : 3).ToArray();
        static double Level(TransferVillage village, int kind) => (double)(village.Stock[kind] + village.Incoming[kind]) / village.Capacity[kind];
        var average = kinds.ToDictionary(kind => kind, kind => villages.Average(x => Level(x, kind)));
        var received = villages.ToDictionary(x => x.Id, _ => default(ResourceAmount));

        foreach (var from in villages.OrderByDescending(x => kinds.Sum(kind => Level(x, kind) - average[kind])))
        {
            Shipment? best = null;
            foreach (var to in villages.Where(x => x.Id != from.Id))
            {
                long Amount(int kind)
                {
                    if (!kinds.Contains(kind)) return 0;
                    var fromLevel = Level(from, kind);
                    var toLevel = Level(to, kind) + (double)received[to.Id][kind] / to.Capacity[kind];
                    if (fromLevel - toLevel <= thresholdPercent / 100.0) return 0;
                    if (fromLevel <= average[kind] || toLevel >= average[kind]) return 0;
                    var amount = Math.Min((fromLevel - average[kind]) * from.Capacity[kind], (average[kind] - toLevel) * to.Capacity[kind]);
                    // Resources on their way to the giver count for its level, but it cannot send them yet
                    return Math.Min((long)amount, from.Stock[kind]);
                }

                var fit = Fit(new(Amount(0), Amount(1), Amount(2), Amount(3)), long.MaxValue);
                if (fit is { } value && value.Total > (best?.Amount.Total ?? 0)) best = new(from, to, value);
            }

            if (best is null) continue;
            shipments.Add(best);
            received[best.To.Id] += best.Amount;
        }

        return [.. shipments.OrderByDescending(x => x.Amount.Total)];
    }

    /// <summary>Shrinks to what the merchants can carry, in steps of 100. Null when too little is left.</summary>
    public static ResourceAmount? Fit(ResourceAmount amount, long carry)
    {
        if (amount.Total > carry)
        {
            var factor = (double)carry / amount.Total;
            amount = amount.Select(x => (long)(x * factor));
        }

        amount = amount.Select(x => x / Step * Step);
        return amount.Total >= MinSend ? amount : null;
    }

    private static ResourceAmount Room(TransferVillage village)
        => Percent(village, village.FillWarehouse, village.FillGranary) - (village.Stock + village.Incoming);

    private static ResourceAmount Percent(TransferVillage village, int warehouse, int granary)
    {
        var ground = village.Warehouse * warehouse / 100;
        return new(ground, ground, ground, village.Granary * granary / 100);
    }

    private static double Fullness(TransferVillage village)
    {
        var stock = village.Stock + village.Incoming;
        return (stock.Total - stock.Crop) / (3.0 * village.Warehouse) + (double)stock.Crop / village.Granary;
    }
}
