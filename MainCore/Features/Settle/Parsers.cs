using System.Text.RegularExpressions;

namespace MainCore.Features.Settle;

public static partial class Parsers
{
    public const int SettlersPerVillage = 3;

    private static ILocator GetSettlerRow(this IPage page, TroopEnums settler) => page.Locator($"div.troop:has(.tit img.unit.u{(int)settler})");

    /// <summary>There is no input while the building has no free expansion slot.</summary>
    public static ILocator GetSettlerInput(this IPage page, TroopEnums settler) => page.GetSettlerRow(settler).Locator(".cta input.text");

    public static ILocator GetSettlerTrainButton(this IPage page) => page.Locator("button#s1.startTraining:not(.gold):not(.disabled)");

    /// <summary>Settlers at home, or null when this is not a page that trains settlers.</summary>
    public static async Task<int?> GetSettlersAtHome(this IPage page, TroopEnums settler)
    {
        var info = page.GetSettlerRow(settler).Locator(".tit .furtherInfo");
        return await info.CountAsync() == 0 ? null : Digits(await info.First.InnerTextAsync());
    }

    public static async Task<int> GetSettlersInTraining(this IPage page, TroopEnums settler)
    {
        var rows = page.Locator($"table.under_progress tbody tr:has(td.desc img.unit.u{(int)settler}) td.desc");
        return (await rows.AllInnerTextsAsync()).Sum(Digits);
    }

    /// <summary>How many the resources of the village allow.</summary>
    public static async Task<int> GetMaxSettlers(this IPage page, TroopEnums settler)
    {
        var link = page.GetSettlerRow(settler).Locator(".cta a");
        return await link.CountAsync() == 0 ? 0 : Digits(await link.Last.InnerTextAsync());
    }

    public static async Task<string> GetNoSlotReason(this IPage page, TroopEnums settler)
    {
        var reason = page.GetSettlerRow(settler).Locator(".noExpansionSlot");
        return await reason.CountAsync() == 0 ? "no free expansion slot" : (await reason.First.InnerTextAsync()).Trim();
    }

    /// <summary>"Villages 15/15" above the village list: villages now and how many the culture points allow.</summary>
    public static async Task<(int Villages, int Limit)?> GetVillageLimit(this IPage page)
    {
        var slots = page.Locator("#sidebarBoxVillageList .expansionSlotInfo .slots");
        if (await slots.CountAsync() == 0) return null;

        var parts = (await slots.First.InnerTextAsync()).Split('/').Select(Digits).ToArray();
        return parts.Length == 2 && parts[1] > 0 ? (parts[0], parts[1]) : null;
    }

    /// <summary>In the open details of a tile. Without 3 settlers the game shows plain text instead.</summary>
    public static ILocator GetFoundLink(this IPage page) => page.Locator("#tileDetails a[href*='eventType=10']:not(.disabled)");

    /// <summary>Only a link of the game itself: event type 10 is "Found new village".</summary>
    public static bool IsFoundLink(string? href) => href is not null && FoundLinkRegex().IsMatch(href);

    public static ILocator GetFoundButton(this IPage page) => page.Locator("#content form button.green:not(.gold):not(.disabled):not([disabled])");

    private static int Digits(string text) => int.TryParse(string.Concat(text.Where(char.IsAsciiDigit)), out var value) ? value : 0;

    [GeneratedRegex("^/(?!/).*[?&]eventType=10(?![0-9])")]
    private static partial Regex FoundLinkRegex();
}
