namespace MainCore.Features.AddFarm;

/// <summary>
/// Adds the nearest villages of the map to the farm list. Only the coordinate box, the map and its dialogs are used:
/// the game loads the villages by itself, the bot reads what arrives.
/// </summary>
[Handler]
public sealed partial class AddFromMapCommand(ILogger logger, MapMemory mapMemory)
{
    /// <param name="Done">How many tiles, counted from the nearest, are finished.</param>
    /// <param name="Save">Called with the villages added so far and the new <paramref name="Done"/>.</param>
    public sealed record Command(IChromeBrowser Browser, AccountId AccountId, int X, int Y, int Radius, int Done, MapFilter Filter, FarmListInfo FarmList, int Limit, Action<int, int> Save) : ICommand
    {
        public string Name => nameof(AddFromMapCommand).Humanize();
    }

    private const int VillagesPerRound = 10;
    private const int BlocksPerRound = 20;
    private const int MaxFailures = 3;

    /// <returns>True when no village is left inside the circle.</returns>
    private async ValueTask<Result<bool>> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, accountId, x, y, radius, done, filter, farmList, limit, save) = command;
        var page = browser.CurrentPage;
        var tiles = mapMemory.Get(accountId);

        using var map = new MapReader(browser, tiles);
        var result = await map.Open();
        if (result.IsFailed) return result;

        var (added, villages, blocks, failures) = (0, 0, 0, 0);
        while (added < limit && villages < VillagesPerRound && blocks < BlocksPerRound)
        {
            if (cancellationToken.IsCancellationRequested) return Cancel.Error;

            var (village, block, index) = tiles.Next(x, y, radius, done, filter);
            if (village is null && block is null) return true;

            done = index;
            try
            {
                if (block is { } center)
                {
                    blocks++;
                    await map.ReadBlock(center.X, center.Y, cancellationToken);
                    // Without the own village the own alliance is unknown
                    if (center == (x, y) && tiles.Get(x, y) is null)
                    {
                        logger.Warning("The own village is not on the map at ({X}|{Y}). Nothing is added", x, y);
                        return Stop.Error;
                    }
                    continue;
                }

                villages++;
                // One try for each village: a tile that does not open must not hold up the rest
                done = index + 1;
                await map.OpenTile(village!.X, village.Y, cancellationToken);
                if (await browser.AddOpenVillage(page, farmList, village.X, village.Y, cancellationToken))
                {
                    added++;
                    logger.Information("Added {Player} ({X}|{Y}), population {Population}, {Distance:0.0} fields away, to {FarmList}",
                        village.Player, village.X, village.Y, village.Population, FarmListRules.Distance(x, y, village.X, village.Y), farmList.Name);
                }
                failures = 0;
                save(added, done);
                await map.CloseDialogs();
            }
            catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
            {
                logger.Warning("The map did not answer as expected: {Message}", ex.Message.Split('\n')[0]);
                await map.CloseDialogs();
                if (++failures >= MaxFailures) return Skip.Error;
            }
        }
        logger.Information("This round: {Blocks} map areas read, {Added} villages added", blocks, added);
        return false;
    }
}
