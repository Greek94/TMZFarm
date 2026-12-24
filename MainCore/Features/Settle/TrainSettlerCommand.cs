using System.Diagnostics;

using MainCore.Features.Navigate;

namespace MainCore.Features.Settle;

/// <summary>Trains one settler on the open page. Presses once and tells whether the game shows it in training.</summary>
[Handler]
public sealed partial class TrainSettlerCommand(ILogger logger)
{
    public sealed record Command(IChromeBrowser Browser, VillageId VillageId, TroopEnums Settler) : ICommand
    {
        public string Name => nameof(TrainSettlerCommand).Humanize();
    }

    private async ValueTask<bool> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, villageId, settler) = command;
        var page = browser.CurrentPage;

        var before = await page.GetSettlersInTraining(settler);
        var result = await browser.Input(page.GetSettlerInput(settler), "1");
        if (result.IsFailed) return false;

        if (!await page.GetVillageNode(villageId).IsActive())
        {
            logger.Warning("Settler is not trained: another village is open");
            return false;
        }

        result = await browser.Click(page.GetSettlerTrainButton());
        if (result.IsFailed) return false;

        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < TimeSpan.FromSeconds(15))
        {
            try
            {
                if (await browser.CurrentPage.GetSettlersInTraining(settler) > before) return true;
            }
            catch (PlaywrightException)
            {
                // The button reloads the page
            }
            await Task.Delay(300, cancellationToken);
        }
        return false;
    }
}
