using MainCore.Features.Navigate;

namespace MainCore.Features.AddFarm;

/// <summary>
/// Adds players of the statistics to the farm lists of a village, from the smallest population up.
/// Runs without a break until all are added: attack checks and other tasks of the account wait for it.
/// </summary>
[Handler]
public sealed partial class AddFarmTask(
    ILogger logger,
    IDbContextFactory<AppDbContext> contextFactory,
    ChromeManager chromeManager,
    SwitchVillageCommand.Handler switchVillageCommand,
    ToBuildingByTypeCommand.Handler toBuildingCommand,
    SwitchTabCommand.Handler switchTabCommand,
    PrepareFarmListCommand.Handler prepareFarmListCommand,
    AddPlayerCommand.Handler addPlayerCommand,
    AddFromMapCommand.Handler addFromMapCommand)
{
    public sealed class Task(AccountId accountId) : AccountTask(accountId)
    {
        protected override string TaskName => nameof(AddFarmTask).Humanize();
    }

    private const int MaxFailures = 3;
    private const int FarmListTab = 4;

    /// <summary>In fields, for the map.</summary>
    public const int MaxRadius = 100;

    private async ValueTask<Result> HandleAsync(Task task, CancellationToken cancellationToken)
    {
        while (true)
        {
            // Ok means the list is full and more are wanted: go on with the next list at once
            var result = await FillList(task, cancellationToken);
            if (result.IsFailed) return result;
            if (cancellationToken.IsCancellationRequested) return Cancel.Error;
        }
    }

    private async Task<Result> FillList(Task task, CancellationToken cancellationToken)
    {
        using var context = contextFactory.CreateDbContext();
        var settings = context.AccountsSetting.Where(x => x.AccountId == task.AccountId.Value).ToDictionary(x => x.Setting, x => x.Value);
        var remaining = settings[AccountSettingEnums.FarmAddRemaining];
        if (remaining <= 0) return Skip.Error;

        var villageId = new VillageId(settings[AccountSettingEnums.FarmAddVillage]);
        var village = context.Villages.FirstOrDefault(x => x.AccountId == task.AccountId.Value && x.Id == villageId.Value);
        if (village is null)
        {
            logger.Warning("The village for the farm list is not chosen");
            Save(context, task.AccountId, AccountSettingEnums.FarmAddRemaining, 0);
            return Skip.Error;
        }

        var browser = chromeManager.Get(task.AccountId);
        var result = await OpenFarmLists(browser, villageId, cancellationToken);
        if (result.HasError<Skip>()) Save(context, task.AccountId, AccountSettingEnums.FarmAddRemaining, 0);
        if (result.IsFailed) return result;

        var isMap = settings[AccountSettingEnums.FarmAddSource] == (int)FarmSourceEnums.Map;

        var farmList = await prepareFarmListCommand.HandleAsync(
            new(browser, villageId, village.Name, settings[AccountSettingEnums.FarmAddTroop], settings[AccountSettingEnums.FarmAddAmount], isMap ? FarmListRules.MapPrefix : FarmListRules.Prefix), cancellationToken);
        if (farmList.IsFailed)
        {
            if (farmList.HasError<Skip>()) Save(context, task.AccountId, AccountSettingEnums.FarmAddRemaining, 0);
            return farmList.ToResult();
        }

        if (isMap)
        {
            var isDone = await addFromMapCommand.HandleAsync(new(
                browser, task.AccountId, village.X, village.Y,
                Math.Clamp(settings[AccountSettingEnums.FarmAddMaxDistance], 1, MaxRadius),
                settings[AccountSettingEnums.FarmMapDone],
                new(settings[AccountSettingEnums.FarmAddMinPopulation], settings[AccountSettingEnums.FarmAddMaxPopulation], settings[AccountSettingEnums.FarmMapNoAlliance] == 1),
                farmList.Value, Math.Min(remaining, farmList.Value.Max - farmList.Value.Count),
                (added, done) =>
                {
                    Save(context, task.AccountId, AccountSettingEnums.FarmAddRemaining, remaining - added);
                    Save(context, task.AccountId, AccountSettingEnums.FarmMapDone, done);
                }), cancellationToken);

            if (isDone.HasError<Skip>()) logger.Warning("Adding farms is stopped after several failures in a row");
            else if (isDone.IsFailed) return isDone.ToResult();
            else if (isDone.Value) logger.Information("No more villages fit within {Distance} fields", settings[AccountSettingEnums.FarmAddMaxDistance]);
            else if (context.IsAddFarmEnable(task.AccountId)) return Rest();
            else logger.Information("Adding farms is done");

            Save(context, task.AccountId, AccountSettingEnums.FarmAddRemaining, 0);
            return Skip.Error;
        }

        var player = context.Accounts.First(x => x.Id == task.AccountId.Value).Username;
        var rank = settings[AccountSettingEnums.FarmAddRank];
        var alliance = await OpenStatistics(browser, player, rank, cancellationToken);
        if (alliance.IsFailed) return alliance.ToResult();

        var room = Math.Min(remaining, farmList.Value.Max - farmList.Value.Count);
        var failures = 0;
        while (true)
        {
            var players = await browser.CurrentPage.GetPlayers();
            for (var i = players.Count - 1; i >= 0; i--)
            {
                if (rank > 0 && players[i].Rank > rank) continue;
                if (cancellationToken.IsCancellationRequested) return Cancel.Error;
                if (room <= 0) return Next();

                if (players[i].Name != player && !FarmListRules.IsFriend(alliance.Value, players[i].Alliance))
                {
                    var added = await addPlayerCommand.HandleAsync(
                        new(browser, browser.CurrentPage.GetPlayerLinks().Nth(i), players[i].Name, farmList.Value, village.X, village.Y, settings[AccountSettingEnums.FarmAddMaxDistance], room), cancellationToken);
                    if (added.IsFailed)
                    {
                        if (++failures >= MaxFailures)
                        {
                            // Not a pause: the attack checks must go on
                            logger.Warning("Adding farms is stopped after several failures in a row");
                            Save(context, task.AccountId, AccountSettingEnums.FarmAddRemaining, 0);
                            return Skip.Error;
                        }
                    }
                    else
                    {
                        failures = 0;
                        room -= added.Value;
                        remaining -= added.Value;
                        Save(context, task.AccountId, AccountSettingEnums.FarmAddRemaining, remaining);
                    }
                    if (cancellationToken.IsCancellationRequested) return Cancel.Error;
                }

                rank = players[i].Rank - 1;
                Save(context, task.AccountId, AccountSettingEnums.FarmAddRank, rank);
                if (rank <= 0)
                {
                    logger.Information("The first player of the statistics is reached");
                    Save(context, task.AccountId, AccountSettingEnums.FarmAddRemaining, 0);
                    return Skip.Error;
                }
            }

            result = await browser.Click(browser.CurrentPage.GetPreviousPageButton());
            if (result.IsFailed) return result;
            result = await browser.Wait(GetRank(browser.CurrentPage, rank));
            if (result.IsFailed) return result;
        }

        Result Next()
        {
            if (remaining > 0) return Result.Ok();
            logger.Information("Adding farms is done, the next player has rank {Rank}", rank);
            return Skip.Error;
        }
    }

    private async Task<Result> OpenFarmLists(IChromeBrowser browser, VillageId villageId, CancellationToken cancellationToken)
    {
        var result = await switchVillageCommand.HandleAsync(new(browser, villageId), cancellationToken);
        if (result.IsFailed) return result;
        result = await browser.Wait(browser.CurrentPage.Locator($"#sidebarBoxVillageList div.listEntry.village.active[data-did='{villageId}']"));
        if (result.IsFailed) return result;
        result = await toBuildingCommand.HandleAsync(new(browser, BuildingEnums.RallyPoint), cancellationToken);
        if (result.IsFailed) return result;
        result = await switchTabCommand.HandleAsync(new(browser, FarmListTab), cancellationToken);
        if (result.IsFailed) return result;
        result = await browser.Wait(browser.CurrentPage.GetCreateListButton());
        if (result.IsFailed)
        {
            logger.Warning("Farm lists cannot be opened. This account may not have Gold Club");
            return Skip.Error;
        }
        // The lists are drawn a moment after the button
        await System.Threading.Tasks.Task.Delay(1500, cancellationToken);
        return Result.Ok();
    }

    /// <returns>The tag of the player's own alliance, empty without one.</returns>
    private async Task<Result<string>> OpenStatistics(IChromeBrowser browser, string player, int rank, CancellationToken cancellationToken)
    {
        var page = browser.CurrentPage;
        var result = await browser.Click(page.GetStatisticsButton());
        if (result.IsFailed) return result;
        result = await browser.Wait(page.GetPlayerLinks().First);
        if (result.IsFailed) return result;

        // The statistics open on the page of the player
        var own = (await page.GetPlayers()).Where(x => x.Name == player).ToList();
        if (own.Count == 0)
        {
            logger.Warning("{Player} is not on the first page shown, so the own alliance is unknown. Nothing is added", player);
            return Stop.Error;
        }

        if (rank <= 0)
        {
            result = await browser.Click(page.GetLastPageButton());
            if (result.IsFailed) return result;
            await page.GetLastPageButton().WaitForAsync(new() { State = WaitForSelectorState.Detached, Timeout = 10_000 });
            result = await browser.Wait(page.GetPlayerLinks().First);
        }
        else
        {
            result = await browser.Input(page.GetRankInput(), $"{rank}");
            if (result.IsFailed) return result;
            result = await browser.Click(page.GetRankButton());
            if (result.IsFailed) return result;
            result = await browser.Wait(GetRank(page, rank));
        }
        if (result.IsFailed) return result;
        return own[0].Alliance;
    }

    private static ILocator GetRank(IPage page, int rank)
        => page.Locator("#content td.ra").Filter(new() { HasTextRegex = new($@"^\s*{rank}\.\s*$") });

    /// <summary>A pause between rounds, told in the log so the bot does not look stuck.</summary>
    private Result Rest()
    {
        var next = DateTime.Now.AddSeconds(Random.Shared.Next(60, 180));
        logger.Information("Adding farms goes on at {Next:HH:mm:ss}", next);
        return ReSchedule.Error(next);
    }

    private static void Save(AppDbContext context, AccountId accountId, AccountSettingEnums setting, int value)
        => context.SaveSetting(accountId, setting, value);
}
