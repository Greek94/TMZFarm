namespace MainCore.Features.ProductionBonus;

public static class Parsers
{
    private const string Dialog = ".dialog.paymentShopV5";

    /// <summary>
    /// Resources without a production bonus. The arrow is always in the stock bar; only an active bonus gives it a type:
    /// videoFeature (+15%), premiumFeature (+25%, gold) or quest.
    /// </summary>
    public static async Task<List<ProductionBonusEnums>> GetMissingProductionBonuses(this IPage page)
    {
        var missing = new List<ProductionBonusEnums>();
        foreach (var resource in Enum.GetValues<ProductionBonusEnums>())
        {
            var arrow = page.Locator($"a.stockBarButton.resource{(int)resource} svg.advantageBonusArrow");
            // No arrow at all means the page is not what we expect: do not act on it
            if (await arrow.CountAsync() == 0) continue;

            var classes = (await arrow.First.GetAttributeAsync("class") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (!classes.Any(x => x is "videoFeature" or "premiumFeature" or "quest")) missing.Add(resource);
        }
        return missing;
    }

    public static ILocator GetGoldCoin(this IPage page) => page.Locator("svg.goldCoin").First;

    /// <summary>The coin opens the shop on "Buy Gold"; Advantages is the last tab in every language.</summary>
    public static ILocator GetAdvantagesTab(this IPage page) => page.Locator($"{Dialog} a.tabItem").Last;

    public static ILocator GetProductionBonusBox(this IPage page, ProductionBonusEnums resource)
        => page.Locator($"{Dialog} .advantagesBonusBox.{resource.ToString().ToLowerInvariant()}ProductionBonus");

    /// <summary>The free (video) button only. The gold buttons in the same box must never be matched.</summary>
    public static ILocator GetFreeProductionBonusButton(this IPage page, ProductionBonusEnums resource)
        => page.Locator($"{Dialog} .advantagesBonusBox.{resource.ToString().ToLowerInvariant()}ProductionBonus:not(.active) button.purple:not(.gold)");

    public static ILocator GetVideoDialog(this IPage page) => page.Locator("#videoFeature");

    public static ILocator GetVideoInfoScreen(this IPage page) => page.Locator("#videoFeature.infoScreen");

    public static ILocator GetWatchVideoButton(this IPage page) => page.Locator("#videoFeature.infoScreen button.purple");
}
