namespace MainCore.Features.AddFarm;

/// <param name="Village">The village the troops are sent from.</param>
public sealed record FarmListInfo(int Id, string Village, string Name, int Count, int Max);

/// <summary>The limits of the game: a number of targets for each list, and a number of lists for the account.</summary>
public static class FarmListRules
{
    /// <summary>Used only when the page does not show the limit.</summary>
    public const int DefaultMax = 100;

    /// <summary>First name of the lists filled from the statistics.</summary>
    public const string Prefix = "Statistik";

    /// <summary>First name of the lists filled from the map.</summary>
    public const string MapPrefix = "Peta";

    private const int MapSize = 401;

    /// <summary>The first list of the bot in this village that still has room, null when a new one is needed.</summary>
    public static FarmListInfo? FindFree(IEnumerable<FarmListInfo> lists, string village, string prefix = Prefix)
        => lists.Where(x => x.Village == village && GetNumber(x.Name, prefix) > 0 && x.Count < x.Max).MinBy(x => GetNumber(x.Name, prefix));

    /// <summary>The own alliance and its wings, such as TT and TT+.</summary>
    public static bool IsFriend(string ownAlliance, string alliance)
        => ownAlliance != "" && alliance.StartsWith(ownAlliance, StringComparison.OrdinalIgnoreCase);

    public static bool CanCreate(int lists, int maxLists) => lists < maxLists;

    /// <summary>"Statistik", then "Statistik 2" and so on: the first name no list of the account has.</summary>
    public static string GetNewName(IEnumerable<FarmListInfo> lists, string prefix = Prefix)
    {
        var used = lists.Select(x => GetNumber(x.Name, prefix)).ToHashSet();
        var number = Enumerable.Range(1, used.Count + 1).First(x => !used.Contains(x));
        return number == 1 ? prefix : $"{prefix} {number}";
    }

    /// <summary>The map has no edge: leaving on one side enters on the other.</summary>
    public static double Distance(int x1, int y1, int x2, int y2)
    {
        static double Side(int a, int b)
        {
            var direct = Math.Abs(a - b);
            return Math.Min(direct, MapSize - direct);
        }
        return Math.Sqrt(Math.Pow(Side(x1, x2), 2) + Math.Pow(Side(y1, y2), 2));
    }

    /// <summary>0 for a list that was not made by the bot.</summary>
    private static int GetNumber(string name, string prefix)
    {
        if (name == prefix) return 1;
        return name.StartsWith(prefix + " ", StringComparison.Ordinal) && int.TryParse(name.AsSpan(prefix.Length + 1), out var number) && number > 1 ? number : 0;
    }
}
