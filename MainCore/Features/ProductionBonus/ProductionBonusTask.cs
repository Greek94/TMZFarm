using MainCore.Features.Login;

namespace MainCore.Features.ProductionBonus;

/// <summary>
/// Keeps the free +15% production bonus (8 hours, one video per resource) running. Never uses gold.
/// One resource per run, so other tasks are not held up by four videos in a row.
/// </summary>
[Handler]
public sealed partial class ProductionBonusTask(
    IDbContextFactory<AppDbContext> contextFactory,
    ILogger logger,
    ChromeManager chromeManager,
    OpenAdvantagesCommand.Handler openAdvantagesCommand,
    WatchBonusVideoCommand.Handler watchBonusVideoCommand)
{
    public sealed class Task(AccountId accountId) : AccountTask(accountId)
    {
        protected override string TaskName => nameof(ProductionBonusTask).Humanize();

        /// <summary>Resources whose video failed since the last pause.</summary>
        public HashSet<ProductionBonusEnums> Failed { get; } = [];
    }

    private async ValueTask<Result> HandleAsync(Task task, CancellationToken cancellationToken)
    {
        if (!IsEnable(task.AccountId)) return Skip.Error;

        var browser = chromeManager.Get(task.AccountId);
        var result = await browser.Refresh();
        if (result.IsFailed) return result;

        // Logged out: the page has no stock bar, which must not be read as "nothing is missing".
        if (!await browser.CurrentPage.IsIngamePage()) return ReSchedule.Error(DateTime.Now.AddSeconds(1));

        var missing = await browser.CurrentPage.GetMissingProductionBonuses();
        missing.RemoveAll(task.Failed.Contains);
        if (missing.Count == 0)
        {
            if (task.Failed.Count == 0) logger.Information("No production bonus is missing");
            task.Failed.Clear();
            return ReSchedule.Error(DateTime.Now.AddMinutes(Random.Shared.Next(30, 61)));
        }

        var resource = missing[0];
        logger.Information("Production bonus is missing for {Resources}", string.Join(", ", missing));

        if (await Activate(browser, resource, cancellationToken))
        {
            logger.Information("Production bonus +15% is active for {Resource}", resource);
        }
        else
        {
            logger.Warning("Production bonus for {Resource} is not activated. Will try again later", resource);
            task.Failed.Add(resource);
        }

        // Closes the dialog and the video, whatever state they are in
        result = await browser.Refresh();
        if (result.IsFailed) return result;

        return ReSchedule.Error(DateTime.Now.AddSeconds(Random.Shared.Next(5, 16)));
    }

    /// <summary>A missing video is normal, so failures here must not pause the account.</summary>
    private async Task<bool> Activate(IChromeBrowser browser, ProductionBonusEnums resource, CancellationToken cancellationToken)
    {
        var result = await openAdvantagesCommand.HandleAsync(new(browser, resource), cancellationToken);
        if (result.IsFailed) return false;

        result = await watchBonusVideoCommand.HandleAsync(new(browser, resource), cancellationToken);
        if (result.IsFailed) return false;

        // The stock bar is the proof, the dialog may already be closed
        result = await browser.Refresh();
        if (result.IsFailed) return false;
        return !(await browser.CurrentPage.GetMissingProductionBonuses()).Contains(resource);
    }

    private bool IsEnable(AccountId accountId)
    {
        using var context = contextFactory.CreateDbContext();
        return context.IsProductionBonusEnable(accountId);
    }
}
