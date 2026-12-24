using MainCore.Features.Navigate;
using MainCore.Features.UseHeroItem;

namespace MainCore.Features.StartAdventure;

[Handler]
public sealed partial class StartAdventureTask(
    ILogger logger,
    ChromeManager chromeManager,
    IDbContextFactory<AppDbContext> contextFactory,
    WearHelmetCommand.Handler wearHelmetCommand,
    ToDorfCommand.Handler toDorfCommand,
    OpenAdventurePanelCommand.Handler openAdventurePanelCommand,
    ExploreAdeventureCommand.Handler exploreAdeventureCommand)
{
    public sealed class Task(AccountId accountId) : AccountTask(accountId)
    {
        protected override string TaskName => nameof(StartAdventureTask).Humanize();
    }

    private async ValueTask<Result> HandleAsync(Task task, CancellationToken cancellationToken)
    {
        var browser = chromeManager.Get(task.AccountId);

        var canStartAdventure = await CanStartAdventure(browser.CurrentPage);
        if (!canStartAdventure) return Skip.Error;

        Result result;
        if (IsHelmetSwapEnable(task.AccountId))
        {
            await wearHelmetCommand.HandleAsync(new(browser, HelmetExtension.Experience, null), cancellationToken);
            result = await toDorfCommand.HandleAsync(new(browser, 1), cancellationToken);
            if (result.IsFailed) return result;
        }

        result = await openAdventurePanelCommand.HandleAsync(new(browser), cancellationToken);
        if (result.IsFailed) return result;

        result = await exploreAdeventureCommand.HandleAsync(new(browser), cancellationToken);
        if (result.IsFailed) return result;

        var adventureDuration = await browser.CurrentPage.GetAdventureDuration();
        return ReSchedule.Error(DateTime.Now.Add(adventureDuration * 2));
    }

    private bool IsHelmetSwapEnable(AccountId accountId)
    {
        using var context = contextFactory.CreateDbContext();
        return context.BooleanByName(accountId, AccountSettingEnums.HelmetSwap);
    }

    private async Task<bool> CanStartAdventure(IPage page, bool isLogged = true)
    {
        var heroState = await page.GetHeroState();

        if (heroState.Health <= 30)
        {
            if (isLogged) logger.Information("Hero health is too low to start adventure ({Health} < 31)", heroState.Health);
            return false;
        }

        if (!heroState.IsAtHome)
        {
            if (isLogged) logger.Information("Hero is not at home, cannot start adventure");
            return false;
        }

        if (!heroState.IsAdventureReady)
        {
            if (isLogged) logger.Information("No adventure available");
            return false;
        }
        return true;
    }
}