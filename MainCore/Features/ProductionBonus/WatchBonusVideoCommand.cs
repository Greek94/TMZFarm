using System.Diagnostics;

namespace MainCore.Features.ProductionBonus;

/// <summary>Presses the free button of one resource in the open Advantages dialog and waits until its video is over.</summary>
[Handler]
public sealed partial class WatchBonusVideoCommand(ILogger logger)
{
    private static readonly TimeSpan OpenTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan VideoTimeout = TimeSpan.FromMinutes(3);

    public sealed record Command(IChromeBrowser Browser, ProductionBonusEnums Resource) : ICommand
    {
        public string Name => $"{nameof(WatchBonusVideoCommand).Humanize()} [{Resource}]";
    }

    private async ValueTask<Result> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, resource) = command;
        var page = browser.CurrentPage;

        var button = page.GetFreeProductionBonusButton(resource);
        if (await button.CountAsync() == 0)
        {
            logger.Information("No free bonus for {Resource} right now", resource);
            return Skip.Error;
        }

        var result = await browser.Click(button.First);
        if (result.IsFailed) return result;

        var dialog = page.GetVideoDialog();
        if (!await WaitUntil(async () => await dialog.CountAsync() > 0, OpenTimeout, cancellationToken))
        {
            logger.Warning("The video for {Resource} did not show", resource);
            return Skip.Error;
        }

        // Asked before the first video; it may show a moment after the dialog
        if (await WaitUntil(async () => await page.GetVideoInfoScreen().CountAsync() > 0, TimeSpan.FromSeconds(3), cancellationToken))
        {
            result = await browser.Click(page.GetWatchVideoButton().First);
            if (result.IsFailed) return result;
        }

        if (!await WaitUntil(async () => await dialog.CountAsync() == 0, VideoTimeout, cancellationToken))
        {
            logger.Warning("The video for {Resource} did not finish", resource);
            return Skip.Error;
        }

        return Result.Ok();
    }

    private static async Task<bool> WaitUntil(Func<Task<bool>> condition, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        while (!await condition())
        {
            if (watch.Elapsed >= timeout) return false;
            await Task.Delay(500, cancellationToken);
        }
        return true;
    }
}
