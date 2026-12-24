using MainCore.Features.AddFarm;
using MainCore.Features.Navigate;

namespace MainCore.Features.Settle;

/// <summary>Trains settlers one by one up to three, and founds a village with them when the culture points allow it.</summary>
[Handler]
public sealed partial class SettleTask(
    ChromeManager chromeManager,
    IDbContextFactory<AppDbContext> contextFactory,
    ILogger logger,
    ToDorfCommand.Handler toDorfCommand,
    ToBuildingByLocationCommand.Handler toBuildingCommand,
    SwitchTabCommand.Handler switchTabCommand,
    TrainSettlerCommand.Handler trainSettlerCommand,
    FoundVillageCommand.Handler foundVillageCommand,
    SettlerReserve reserve)
{
    private const int TrainTab = 1;

    private static readonly BuildingEnums[] Homes = [BuildingEnums.Residence, BuildingEnums.Palace, BuildingEnums.CommandCenter];

    public sealed class Task(AccountId accountId, VillageId villageId) : VillageTask(accountId, villageId)
    {
        protected override string TaskName => nameof(SettleTask).Humanize();
    }

    private async ValueTask<Result> HandleAsync(Task task, CancellationToken cancellationToken)
    {
        reserve.End(task.VillageId);
        using var context = contextFactory.CreateDbContext();
        if (!context.IsSettleEnable(task.VillageId)) return Skip.Error;

        var settler = ((TribeEnums)context.ByName(task.VillageId, VillageSettingEnums.Tribe)).GetSettler();
        if (settler == TroopEnums.None)
        {
            logger.Warning("The tribe of this village is not known yet. Load its buildings first");
            return Later(120, 240);
        }

        var browser = chromeManager.Get(task.AccountId);
        var result = await toDorfCommand.HandleAsync(new(browser, 2), cancellationToken);
        if (result.IsFailed) return result;

        var location = -1;
        foreach (var home in Homes)
        {
            location = await browser.CurrentPage.GetBuildingLocation(home);
            if (location != -1) break;
        }
        if (location == -1)
        {
            logger.Information("No Residence, Palace or Command Center in this village yet");
            return Later(120, 240);
        }

        result = await toBuildingCommand.HandleAsync(new(browser, location), cancellationToken);
        if (result.IsFailed) return result;
        result = await switchTabCommand.HandleAsync(new(browser, TrainTab), cancellationToken);
        if (result.IsFailed) return result;

        if (await browser.CurrentPage.GetSettlersAtHome(settler) is not { } atHome)
        {
            logger.Warning("Cannot find settlers on the training page");
            return Later(120, 240);
        }

        if (atHome >= Parsers.SettlersPerVillage) return await Found(context, task, browser, cancellationToken);
        return await Train(context, task, browser, settler, atHome, cancellationToken);
    }

    private async Task<Result> Train(AppDbContext context, Task task, IChromeBrowser browser, TroopEnums settler, int atHome, CancellationToken cancellationToken)
    {
        var page = browser.CurrentPage;
        var total = atHome + await page.GetSettlersInTraining(settler);
        if (total >= Parsers.SettlersPerVillage) return Later(10, 20);
        if (!context.BooleanByName(task.VillageId, VillageSettingEnums.SettlerTrain)) return Later(120, 240);

        if (await page.GetSettlerInput(settler).CountAsync() == 0)
        {
            logger.Information("Cannot train settlers: {Reason}", await page.GetNoSlotReason(settler));
            return Later(120, 240);
        }

        if (await page.GetMaxSettlers(settler) == 0)
        {
            reserve.Start(task.VillageId, DateTime.Now);
            logger.Information("Not enough resources for a settler ({Total}/{Needed})", total, Parsers.SettlersPerVillage);
            return Later(15, 30);
        }

        if (!await trainSettlerCommand.HandleAsync(new(browser, task.VillageId, settler), cancellationToken))
        {
            logger.Warning("Training a settler is not confirmed");
            return Later(30, 60);
        }

        if (total + 1 < Parsers.SettlersPerVillage) reserve.Start(task.VillageId, DateTime.Now);
        logger.Information("Training settler {Total}/{Needed}", total + 1, Parsers.SettlersPerVillage);
        return Later(3, 8);
    }

    private async Task<Result> Found(AppDbContext context, Task task, IChromeBrowser browser, CancellationToken cancellationToken)
    {
        var mode = (SettleModeEnums)context.ByName(task.VillageId, VillageSettingEnums.SettleMode);
        if (mode == SettleModeEnums.None)
        {
            logger.Information("3 settlers are ready, founding is off");
            return Later(120, 240);
        }

        if (await browser.CurrentPage.GetVillageLimit() is not { } limit || limit.Villages >= limit.Limit)
        {
            logger.Information("3 settlers are ready, but the culture points do not allow another village yet");
            return Later(60, 120);
        }

        // A fresh map: valleys are taken all the time
        var tiles = new MapTiles();
        using var map = new MapReader(browser, tiles);
        var result = await map.Open();
        if (result.IsFailed) return result;

        try
        {
            if (await OpenTarget(context, task.VillageId, browser, map, tiles, cancellationToken) is not { } target)
            {
                logger.Warning("No free valley matches the settings");
                return Later(120, 240);
            }

            await foundVillageCommand.HandleAsync(new(browser, task.VillageId, target.X, target.Y, mode != SettleModeEnums.Send), cancellationToken);
        }
        catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
        {
            // Not a pause: the attack checks must go on
            logger.Warning("The map did not answer as expected: {Message}", ex.Message.Split('\n')[0]);
        }
        return Later(60, 120);
    }

    /// <summary>Opens the given coordinates while they are free, otherwise the nearest valley of the chosen type.</summary>
    private static async Task<(int X, int Y)?> OpenTarget(AppDbContext context, VillageId villageId, IChromeBrowser browser, MapReader map, MapTiles tiles, CancellationToken cancellationToken)
    {
        var x = context.ByName(villageId, VillageSettingEnums.SettleX);
        var y = context.ByName(villageId, VillageSettingEnums.SettleY);
        // 0|0 is never free, so it means "not set"
        if ((x, y) != (0, 0))
        {
            await map.OpenTile(x, y, cancellationToken);
            if (await browser.CurrentPage.GetFoundLink().CountAsync() > 0) return (x, y);
            await map.CloseDialogs();
        }

        var type = (ValleyEnums)context.ByName(villageId, VillageSettingEnums.SettleValley);
        if (type == ValleyEnums.None) return null;

        var village = context.Villages.First(v => v.Id == villageId.Value);
        var radius = Math.Clamp(context.ByName(villageId, VillageSettingEnums.SettleDistance), 1, 30);
        var valley = await ValleyFinder.FindNearest(village.X, village.Y, radius, type, async (blockX, blockY) =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            (blockX, blockY) = (MapTiles.Wrap(blockX), MapTiles.Wrap(blockY));
            if (!tiles.IsBlockKnown(blockX, blockY)) await map.ReadBlock(blockX, blockY, cancellationToken);
            return tiles.Valleys;
        });
        if (valley is null) return null;

        await map.OpenTile(valley.X, valley.Y, cancellationToken);
        return (valley.X, valley.Y);
    }

    private static Result Later(int minMinutes, int maxMinutes)
        => ReSchedule.Error(DateTime.Now.AddMinutes(Random.Shared.Next(minMinutes, maxMinutes + 1)));
}
