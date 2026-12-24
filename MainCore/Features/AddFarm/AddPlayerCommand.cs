namespace MainCore.Features.AddFarm;

/// <summary>Opens a player of the statistics in a new tab and saves each village to the farm list, by clicking only.</summary>
[Handler]
public sealed partial class AddPlayerCommand(ILogger logger)
{
    public sealed record Command(IChromeBrowser Browser, ILocator PlayerLink, string PlayerName, FarmListInfo FarmList, int X, int Y, int MaxDistance, int Limit) : ICommand
    {
        public string Name => "";
    }

    private const int Timeout = 10_000;

    /// <returns>How many villages were added. Fails when the pages did not answer as expected.</returns>
    private async ValueTask<Result<int>> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, link, playerName, farmList, _, _, _, _) = command;
        var added = 0;
        IPage? tab = null;
        try
        {
            tab = await browser.CurrentPage.Context.RunAndWaitForPageAsync(
                () => link.ClickAsync(new() { Button = MouseButton.Middle, Timeout = Timeout }), new() { Timeout = Timeout });
            await tab.BringToFrontAsync();

            await tab.GetProfileVillages().First.WaitForAsync(new() { Timeout = Timeout });
            var coordinates = await tab.GetProfileCoordinates();
            var isProfile = true;
            for (var i = 0; i < coordinates.Count && added < command.Limit; i++)
            {
                if (cancellationToken.IsCancellationRequested) break;

                var (x, y) = coordinates[i];
                if (x == int.MinValue) continue;
                if (command.MaxDistance > 0 && FarmListRules.Distance(command.X, command.Y, x, y) > command.MaxDistance)
                {
                    logger.Information("{Player} ({X}|{Y}) is too far", playerName, x, y);
                    continue;
                }

                if (!isProfile)
                {
                    await tab.GoBackAsync(new() { Timeout = Timeout });
                    await tab.GetProfileVillages().First.WaitForAsync(new() { Timeout = Timeout });
                }
                isProfile = false;
                await browser.ClickOrThrow(tab.GetProfileVillages().Nth(i));
                if (await browser.AddOpenVillage(tab, farmList, x, y, cancellationToken))
                {
                    added++;
                    logger.Information("Added {Player} ({X}|{Y}) to {FarmList}", playerName, x, y, farmList.Name);
                }
            }
            return added;
        }
        catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
        {
            logger.Warning("Cannot add {Player}: {Message}", playerName, ex.Message.Split('\n')[0]);
            // What was saved before the failure still counts
            return added > 0 ? added : Retry.Error;
        }
        finally
        {
            if (tab is not null)
            {
                try { await tab.CloseAsync(); }
                catch (PlaywrightException) { /* closed already */ }
            }
        }
    }
}
