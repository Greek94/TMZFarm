using MainCore.Features.Navigate;
using MainCore.Features.Settle;

namespace MainCore.Features.Research;

/// <summary>Keeps one celebration running in the Town Hall.</summary>
[Handler]
public sealed partial class CelebrationTask(
    ChromeManager chromeManager,
    IDbContextFactory<AppDbContext> contextFactory,
    ILogger logger,
    ToBuildingByTypeCommand.Handler toBuildingCommand,
    StartResearchCommand.Handler startResearchCommand,
    SettlerReserve settlerReserve)
{
    public sealed class Task(AccountId accountId, VillageId villageId) : VillageTask(accountId, villageId)
    {
        protected override string TaskName => nameof(CelebrationTask).Humanize();
    }

    private async ValueTask<Result> HandleAsync(Task task, CancellationToken cancellationToken)
    {
        using var context = contextFactory.CreateDbContext();
        var setting = (CelebrationEnums)context.ByName(task.VillageId, VillageSettingEnums.Celebration);
        if (setting == CelebrationEnums.None) return Skip.Error;
        if (settlerReserve.Hold(task.VillageId, logger) is { } hold) return hold;

        var browser = chromeManager.Get(task.AccountId);
        var result = await toBuildingCommand.HandleAsync(new(browser, BuildingEnums.TownHall), cancellationToken);
        if (result.HasError<MissingBuilding>())
        {
            logger.Warning("Disable celebration for this village because there is no Town Hall");
            context.SaveVillageSetting(task.VillageId, new() { [VillageSettingEnums.Celebration] = (int)CelebrationEnums.None });
            return Skip.Error;
        }
        if (result.IsFailed) return result;

        var page = browser.CurrentPage;
        var running = await page.GetRunningResearches();
        if (running.Count == 0)
        {
            if (await Choose(page, setting) is not { } celebration)
            {
                logger.Information("Cannot hold a celebration now (resources or level)");
                return ReSchedule.Error(ResearchSchedule.Retry());
            }

            if (!await startResearchCommand.HandleAsync(new(browser, page.GetCelebrationButton(celebration), $"{celebration} celebration"), cancellationToken))
            {
                logger.Warning("{Celebration} celebration is not confirmed", celebration);
                return ReSchedule.Error(ResearchSchedule.Retry());
            }

            logger.Information("{Celebration} celebration is started", celebration);
            running = await page.GetRunningResearches();
        }

        return ReSchedule.Error(ResearchSchedule.After(running));
    }

    private static async Task<CelebrationEnums?> Choose(IPage page, CelebrationEnums setting)
    {
        CelebrationEnums[] choices = setting switch
        {
            CelebrationEnums.Small => [CelebrationEnums.Small],
            CelebrationEnums.Great => [CelebrationEnums.Great],
            _ => [CelebrationEnums.Great, CelebrationEnums.Small],
        };

        foreach (var choice in choices)
        {
            if (await page.GetCelebrationButton(choice).CountAsync() > 0) return choice;
        }
        return null;
    }
}
