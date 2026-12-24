using System.Text.Json;
using System.Text.RegularExpressions;

namespace MainCore.Features.Settle;

public sealed record Valley(int X, int Y, ValleyEnums Type);

/// <summary>Finds free valleys in what the map of the game shows. It loads blocks of 11 x 9 tiles.</summary>
public static partial class ValleyFinder
{
    public const int BlockWidth = 11;
    public const int BlockHeight = 9;

    public static double Distance(int x1, int y1, int x2, int y2) => Math.Sqrt(Math.Pow(x1 - x2, 2) + Math.Pow(y1 - y2, 2));

    /// <summary>Centers of the blocks that reach into the circle, nearest first, with the distance to their nearest tile.</summary>
    public static List<(int X, int Y, double Nearest)> GetBlocks(int x, int y, int radius)
    {
        var blocks = new List<(int X, int Y, double Nearest)>();
        var columns = radius / BlockWidth + 1;
        var rows = radius / BlockHeight + 1;
        for (var column = -columns; column <= columns; column++)
        {
            for (var row = -rows; row <= rows; row++)
            {
                var dx = Math.Max(0, Math.Abs(column) * BlockWidth - BlockWidth / 2);
                var dy = Math.Max(0, Math.Abs(row) * BlockHeight - BlockHeight / 2);
                var nearest = Math.Sqrt(dx * dx + dy * dy);
                if (nearest <= radius) blocks.Add((x + column * BlockWidth, y + row * BlockHeight, nearest));
            }
        }
        return [.. blocks.OrderBy(b => b.Nearest)];
    }

    /// <summary>Free valleys only: a tile with a village has an owner and another title.</summary>
    public static List<Valley> ReadValleys(JsonElement map)
    {
        var valleys = new List<Valley>();
        if (!map.TryGetProperty("tiles", out var tiles)) return valleys;

        foreach (var tile in tiles.EnumerateArray())
        {
            if (tile.TryGetProperty("did", out _) || tile.TryGetProperty("uid", out _)) continue;
            if (!tile.TryGetProperty("title", out var title) || !tile.TryGetProperty("position", out var position)) continue;

            var match = ValleyRegex().Match(title.GetString() ?? "");
            if (!match.Success) continue;

            var type = (ValleyEnums)int.Parse(match.Groups[1].Value);
            if (type is <= ValleyEnums.None or >= ValleyEnums.Any) continue;
            valleys.Add(new(ReadNumber(position.GetProperty("x")), ReadNumber(position.GetProperty("y")), type));
        }
        return valleys;
    }

    private static int ReadNumber(JsonElement element)
        => element.ValueKind == JsonValueKind.Number ? element.GetInt32() : int.Parse(element.GetString() ?? "0");

    /// <summary>The nearest free valley of the type. Stops reading as soon as no nearer one is possible.</summary>
    /// <param name="readBlock">Reads the block around the tile and gives the free valleys seen so far.</param>
    public static async Task<Valley?> FindNearest(int x, int y, int radius, ValleyEnums type, Func<int, int, Task<IEnumerable<Valley>>> readBlock)
    {
        Valley? best = null;
        var bestDistance = double.MaxValue;
        foreach (var block in GetBlocks(x, y, radius))
        {
            if (block.Nearest >= bestDistance) break;
            foreach (var valley in await readBlock(block.X, block.Y))
            {
                var distance = Distance(x, y, valley.X, valley.Y);
                if (distance > radius || distance >= bestDistance) continue;
                if (type != ValleyEnums.Any && valley.Type != type) continue;
                (best, bestDistance) = (valley, distance);
            }
        }
        return best;
    }

    [GeneratedRegex(@"^\{k\.vt\} \{k\.f([0-9]+)\}$")]
    private static partial Regex ValleyRegex();
}
