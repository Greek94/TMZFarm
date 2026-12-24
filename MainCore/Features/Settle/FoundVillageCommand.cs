using System.Diagnostics;

using MainCore.Features.AddFarm;
using MainCore.Features.Navigate;

namespace MainCore.Features.Settle;

/// <summary>Clicks "Found new village" in the open details of the tile and presses the button of the form once, never twice.</summary>
[Handler]
public sealed partial class FoundVillageCommand(ILogger logger)
{
    public sealed record Command(IChromeBrowser Browser, VillageId VillageId, int X, int Y, bool PreviewOnly) : ICommand
    {
        public string Name => $"{nameof(FoundVillageCommand).Humanize()} [{X}|{Y}]";
    }

    private async ValueTask<bool> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, villageId, x, y, previewOnly) = command;

        var page = browser.CurrentPage;
        var link = page.GetFoundLink();
        if (await page.GetTileCoordinates() != (x, y) || await link.CountAsync() != 1 || !Parsers.IsFoundLink(await link.GetAttributeAsync("href")))
        {
            logger.Warning("Cannot found a village at ({X}|{Y}): the game does not offer it there", x, y);
            return false;
        }

        var result = await browser.Click(link);
        if (result.IsFailed) return false;

        var button = page.GetFoundButton();
        try
        {
            await page.Locator("#content form").First.WaitForAsync(new() { Timeout = 10_000 });
        }
        catch (TimeoutException)
        {
            // Told below: without the form there is no button
        }
        // More than one green button means that this is not the expected form
        if (await button.CountAsync() != 1 || !await page.GetVillageNode(villageId).IsActive())
        {
            logger.Warning("Cannot found a village at ({X}|{Y}): no button (750 of each resource are needed), or another village is open", x, y);
            return false;
        }

        if (previewOnly)
        {
            logger.Information("PREVIEW, not sent: 3 settlers to ({X}|{Y})", x, y);
            return true;
        }

        result = await browser.Click(button);
        var watch = Stopwatch.StartNew();
        while (result.IsSuccess && watch.Elapsed < TimeSpan.FromSeconds(15))
        {
            try
            {
                if (await browser.CurrentPage.GetFoundButton().CountAsync() == 0)
                {
                    logger.Information("3 settlers are sent to found a village at ({X}|{Y})", x, y);
                    return true;
                }
            }
            catch (PlaywrightException)
            {
                // The button loads another page
            }
            await Task.Delay(300, cancellationToken);
        }

        logger.Warning("Founding a village at ({X}|{Y}) is not confirmed", x, y);
        return false;
    }
}
