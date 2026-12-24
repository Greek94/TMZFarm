using System.Text.RegularExpressions;

namespace MainCore.Features.AddFarm;

public static partial class Parsers
{
    // Farm list page
    public static ILocator GetCreateListButton(this IPage page) => page.Locator("#rallyPointFarmList button.createFarmList");

    public static ILocator GetCreateListForm(this IPage page) => page.Locator(".farmListDialog");

    public static async Task<List<FarmListInfo>> GetFarmLists(this IPage page)
    {
        var raw = await page.EvaluateAsync<RawList[]>("""
            () => [...document.querySelectorAll('#rallyPointFarmList .farmListWrapper')].map(list => ({
                Id: Number(list.querySelector('[data-list]')?.dataset.list ?? 0),
                Village: list.closest('.villageWrapper')?.querySelector('.villageHeader .villageName')?.textContent.trim() ?? '',
                Name: list.querySelector('.farmListName .name')?.textContent.trim() ?? '',
                Rows: list.querySelectorAll('tr.slot').length,
                Status: list.querySelector('.farmListStatus')?.textContent ?? '',
                Room: list.querySelector('td.addTarget')?.textContent ?? '',
            }))
            """);
        return [.. raw.Select(x =>
        {
            // "30/100" of an open list, otherwise the second number of "0/30 being raided"
            var room = ReadPair(x.Room);
            var count = Math.Max(x.Rows, room?.First ?? ReadPair(x.Status)?.Second ?? 0);
            return new FarmListInfo(x.Id, x.Village, x.Name, count, room?.Second ?? FarmListRules.DefaultMax);
        })];
    }

    /// <summary>How many farm lists the account has and may have.</summary>
    public static async Task<(int Count, int Max)> GetFarmListLimit(this IPage page)
    {
        var pair = ReadPair(await page.Locator("#rallyPointFarmList .farmListCount").First.TextContentAsync() ?? "");
        return pair ?? (await page.Locator("#rallyPointFarmList .farmListWrapper").CountAsync(), FarmListRules.DefaultMax);
    }

    private static (int First, int Second)? ReadPair(string text)
    {
        // The numbers are wrapped in invisible direction marks
        var match = Pair().Match(Marks().Replace(text, ""));
        return match.Success ? (int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value)) : null;
    }

    // Statistics
    public static ILocator GetStatisticsButton(this IPage page) => page.Locator("#navigation a.statistics");

    public static ILocator GetPlayerLinks(this IPage page) => page.Locator("#content td.pla a");

    public static ILocator GetLastPageButton(this IPage page) => page.Locator("#content .paginator a.last");

    public static ILocator GetPreviousPageButton(this IPage page) => page.Locator("#content .paginator a.previous");

    public static ILocator GetRankInput(this IPage page) => page.Locator("#content input[name='rank']");

    public static ILocator GetRankButton(this IPage page) => page.Locator("#content form button[name='submit']");

    public static async Task<List<StatisticsPlayer>> GetPlayers(this IPage page)
    {
        var raw = await page.EvaluateAsync<StatisticsPlayer[]>("""
            () => [...document.querySelectorAll('#content td.pla a')].map(link => {
                const row = link.closest('tr');
                return {
                    Rank: parseInt(row.querySelector('td.ra')?.textContent ?? '0', 10) || 0,
                    Name: link.textContent.trim(),
                    Alliance: row.querySelector('td.al a')?.textContent.trim() ?? '',
                };
            })
            """);
        return [.. raw];
    }

    // Player and village
    public static ILocator GetProfileVillages(this IPage page) => page.Locator("table.villages td.name a");

    /// <summary>In the same order as <see cref="GetProfileVillages"/>.</summary>
    public static async Task<List<(int X, int Y)>> GetProfileCoordinates(this IPage page)
    {
        var links = await page.Locator("table.villages tbody tr:has(td.name a)")
            .EvaluateAllAsync<string[]>("rows => rows.map(row => row.querySelector('td.coordinates a')?.getAttribute('href') ?? '')");
        return [.. links.Select(x => Coordinates().Match(x)).Select(x => x.Success ? (int.Parse(x.Groups[1].Value), int.Parse(x.Groups[2].Value)) : (int.MinValue, 0))];
    }

    public static ILocator GetFarmListOptions(this IPage page) => page.Locator("#crud-raidlist-button");

    /// <summary>Shown only when a list of the account already has the village.</summary>
    public static ILocator GetKnownFarm(this IPage page) => page.Locator("#crud-raidlist-button .farmListDetails");

    public static ILocator GetSlotForm(this IPage page) => page.Locator(".slotDialog");

    // Map
    public static ILocator GetMapButton(this IPage page) => page.Locator("#navigation a.map");

    public static ILocator GetMap(this IPage page) => page.Locator("#mapContainer");

    public static ILocator GetMapX(this IPage page) => page.Locator("#xCoordInputMap");

    public static ILocator GetMapY(this IPage page) => page.Locator("#yCoordInputMap");

    public static ILocator GetMapSubmit(this IPage page) => page.Locator("#mapCoordEnter button");

    public static ILocator GetDialogClose(this IPage page) => page.Locator(".dialogVisible .dialogCancelButton");

    /// <summary>The coordinates in the title of the open tile, null while none is open.</summary>
    public static async Task<(int X, int Y)?> GetTileCoordinates(this IPage page)
    {
        var title = page.Locator("#tileDetails h1");
        if (await title.CountAsync() == 0) return null;
        return ReadNumber(await title.Locator(".coordinateX").First.TextContentAsync()) is { } x
            && ReadNumber(await title.Locator(".coordinateY").First.TextContentAsync()) is { } y ? (x, y) : null;
    }

    private static int? ReadNumber(string? text)
        => int.TryParse(string.Concat((text ?? "").Replace('\u2212', '-').Where(c => c == '-' || char.IsAsciiDigit(c))), out var value) ? value : null;

    public record struct StatisticsPlayer(int Rank, string Name, string Alliance);

    private record struct RawList(int Id, string Village, string Name, int Rows, string Status, string Room);

    [GeneratedRegex(@"(\d+)\s*/\s*(\d+)")]
    private static partial Regex Pair();

    [GeneratedRegex(@"[^\d/ ]")]
    private static partial Regex Marks();

    [GeneratedRegex(@"x=(-?\d+)&y=(-?\d+)")]
    private static partial Regex Coordinates();
}
