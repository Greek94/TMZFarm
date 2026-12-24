namespace MainCore.Features.TransferResource;

public static class Parsers
{
    private const string Root = "#marketplaceSendResources";

    /// <summary>By its fixed key, because the number of tabs is not the same for every account.</summary>
    public static ILocator GetSendResourcesTab(this IPage page) => page.Locator("#content.build .favorKey5 > a.tabItem");

    public static ILocator GetSendResourcesForm(this IPage page) => page.Locator(Root);

    public static ILocator GetSendInput(this IPage page, string name) => page.Locator($"{Root} input[name='{name}']");

    public static ILocator GetSendButton(this IPage page) => page.Locator($"{Root} button.send:not(.disabled):not([disabled])");

    /// <summary>
    /// Null ("-" on the page) until the game has found a village at the coordinates. The send button is enabled before that.
    /// </summary>
    public static async Task<TimeSpan?> GetSendDuration(this IPage page)
    {
        var value = page.Locator($"{Root} .targetWrapper .duration .value");
        if (await value.CountAsync() == 0) return null;

        // Can be longer than 24 hours, which TimeSpan.Parse does not accept
        var parts = (await value.First.InnerTextAsync()).Split(':').Select(Digits).ToArray();
        return parts.Length == 3 ? TimeSpan.FromSeconds(parts[0] * 3600 + parts[1] * 60 + parts[2]) : null;
    }

    public static async Task<(int Merchants, long Capacity)> GetMerchants(this IPage page)
    {
        var available = await page.Locator($"{Root} .merchantsInformation .available .value").InnerTextAsync();
        var capacity = await page.Locator($"{Root} .merchantsInformation .capacity .value").InnerTextAsync();
        return ((int)Digits(available.Split('/')[0]), Digits(capacity));
    }

    /// <summary>The total of the filled in amounts, as the game counts it.</summary>
    public static async Task<long> GetSendTotal(this IPage page)
        => Digits(await page.Locator($"{Root} .summary .nominator").First.InnerTextAsync());

    public static async Task<int> GetOutgoingDeliveries(this IPage page)
    {
        // Incoming first, then outgoing
        var counts = page.Locator($"{Root} .group .totalCount");
        return await counts.CountAsync() < 2 ? 0 : (int)Digits(await counts.Nth(1).InnerTextAsync());
    }

    private static long Digits(string text)
        => long.TryParse(string.Concat(text.Where(char.IsAsciiDigit)), out var value) ? value : 0;
}
