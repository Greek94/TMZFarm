using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

using MainCore.Features.Settle;

namespace MainCore.Features.AddFarm;

public sealed record MapVillage(int X, int Y, int PlayerId, string Player, int Population, string Alliance);

/// <param name="MaxPopulation">0 for no limit.</param>
public sealed record MapFilter(int MinPopulation, int MaxPopulation, bool NoAllianceOnly);

/// <summary>What the map has shown so far. A tile without a village is known too, as null.</summary>
public sealed partial class MapTiles
{
    private const int NatarsId = 1;
    private const int MapSize = 401;
    private const int MapEdge = 200;
    private const int BlockWidth = 11;
    private const int BlockHeight = 9;

    private readonly ConcurrentDictionary<(int X, int Y), MapVillage?> _tiles = [];

    private readonly ConcurrentDictionary<(int X, int Y), Valley> _valleys = [];

    /// <summary>Free valleys seen so far.</summary>
    public IEnumerable<Valley> Valleys => _valleys.Values;

    public DateTime CreatedAt { get; } = DateTime.Now;

    public bool IsKnown(int x, int y) => _tiles.ContainsKey((x, y));

    public bool IsBlockKnown(int centerX, int centerY) => Block(centerX, centerY).All(_tiles.ContainsKey);

    private static IEnumerable<(int X, int Y)> Block(int centerX, int centerY)
        => from dx in Enumerable.Range(-(BlockWidth / 2), BlockWidth)
           from dy in Enumerable.Range(-(BlockHeight / 2), BlockHeight)
           select (Wrap(centerX + dx), Wrap(centerY + dy));

    public MapVillage? Get(int x, int y) => _tiles.GetValueOrDefault((x, y));

    /// <summary>Reads the answer the game gives to its own map page.</summary>
    public void Add(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("tiles", out var tiles)) return;
        foreach (var tile in tiles.EnumerateArray())
        {
            if (!tile.TryGetProperty("position", out var position)) continue;
            var (x, y) = (ReadNumber(position.GetProperty("x")), ReadNumber(position.GetProperty("y")));
            _tiles[(x, y)] = ReadVillage(tile, x, y);
        }
        foreach (var valley in ValleyFinder.ReadValleys(document.RootElement)) _valleys[(valley.X, valley.Y)] = valley;
    }

    /// <summary>After a block was read: what the game left out is not a village.</summary>
    public void Complete(int centerX, int centerY)
    {
        foreach (var tile in Block(centerX, centerY)) _tiles.TryAdd(tile, null);
    }

    /// <summary>
    /// The nearest village that fits, or the block that must be read first to be sure about it.
    /// Neither when nothing is left in the circle.
    /// </summary>
    /// <param name="done">How many tiles, counted from the nearest, are finished. The order is always the same.</param>
    /// <returns>Index is the value of <paramref name="done"/> that leaves out everything before the village.</returns>
    public (MapVillage? Village, (int X, int Y)? Block, int Index) Next(int x, int y, int radius, int done, MapFilter filter)
    {
        var own = Get(x, y);
        if (own is null) return (null, (x, y), done);

        var offsets = Enumerable.Range(-radius, radius * 2 + 1)
            .SelectMany(dx => Enumerable.Range(-radius, radius * 2 + 1).Select(dy => (dx, dy, Squared: dx * dx + dy * dy)))
            .Where(o => o.Squared <= radius * radius)
            .OrderBy(o => o.Squared).ThenBy(o => o.dx).ThenBy(o => o.dy)
            .Skip(done);
        var index = done;
        foreach (var (dx, dy, _) in offsets)
        {
            var tile = (X: Wrap(x + dx), Y: Wrap(y + dy));
            if (!_tiles.TryGetValue(tile, out var village))
            {
                var column = (int)Math.Round((double)dx / BlockWidth);
                var row = (int)Math.Round((double)dy / BlockHeight);
                return (null, (Wrap(x + column * BlockWidth), Wrap(y + row * BlockHeight)), index);
            }
            if (village is not null && IsTarget(village, own, filter)) return (village, null, index);
            index++;
        }
        return (null, null, index);
    }

    private static bool IsTarget(MapVillage village, MapVillage own, MapFilter filter)
    {
        if (village.PlayerId == own.PlayerId || village.PlayerId == NatarsId) return false;
        if (FarmListRules.IsFriend(own.Alliance, village.Alliance)) return false;
        if (filter.NoAllianceOnly && village.Alliance != "") return false;
        return village.Population >= filter.MinPopulation && (filter.MaxPopulation == 0 || village.Population <= filter.MaxPopulation);
    }

    private static MapVillage? ReadVillage(JsonElement tile, int x, int y)
    {
        if (!tile.TryGetProperty("uid", out var uid) || !tile.TryGetProperty("did", out _) || !tile.TryGetProperty("text", out var text)) return null;
        var match = VillageText().Match(text.GetString() ?? "");
        // An oasis someone holds has an owner, but no population
        if (!match.Success) return null;
        return new(x, y, ReadNumber(uid), Decode(match.Groups[1].Value), int.Parse(match.Groups[2].Value), Decode(match.Groups[3].Value));
    }

    private static string Decode(string text) => System.Net.WebUtility.HtmlDecode(text).Trim();

    private static int ReadNumber(JsonElement element)
        => element.ValueKind == JsonValueKind.Number ? element.GetInt32() : int.Parse(element.GetString() ?? "0");

    /// <summary>The map has no edge: 201 is -200.</summary>
    public static int Wrap(int value) => ((value + MapEdge) % MapSize + MapSize) % MapSize - MapEdge;

    [GeneratedRegex(@"\{k\.spieler\} (.*?)<br ?/?>\s*\{k\.einwohner\} (\d+)<br ?/?>\s*\{k\.allianz\} ?(.*?)<br", RegexOptions.Singleline)]
    private static partial Regex VillageText();
}

/// <summary>Keeps the map of each account for a while, so the next round does not read it again.</summary>
[RegisterSingleton<MapMemory>]
public sealed class MapMemory
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(3);

    private readonly ConcurrentDictionary<AccountId, MapTiles> _maps = [];

    public MapTiles Get(AccountId accountId)
        => _maps.AddOrUpdate(accountId, _ => new(), (_, old) => DateTime.Now - old.CreatedAt > Lifetime ? new() : old);
}
