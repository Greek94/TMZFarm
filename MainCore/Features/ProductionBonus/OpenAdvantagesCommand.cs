namespace MainCore.Features.ProductionBonus;

[Handler]
public static partial class OpenAdvantagesCommand
{
    public sealed record Command(IChromeBrowser Browser, ProductionBonusEnums Resource) : ICommand
    {
        public string Name => nameof(OpenAdvantagesCommand).Humanize();
    }

    private static async ValueTask<Result> HandleAsync(Command command)
    {
        var (browser, resource) = command;

        var result = await browser.Click(browser.CurrentPage.GetGoldCoin());
        if (result.IsFailed) return result;

        var tab = browser.CurrentPage.GetAdvantagesTab();
        result = await browser.Wait(tab);
        if (result.IsFailed) return result;

        result = await browser.Click(tab);
        if (result.IsFailed) return result;

        return await browser.Wait(browser.CurrentPage.GetProductionBonusBox(resource));
    }
}
