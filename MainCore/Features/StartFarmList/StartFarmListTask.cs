using MainCore.Features.Navigate;

namespace MainCore.Features.StartFarmList;

[Handler]
public sealed partial class StartFarmListTask(
    IDbContextFactory<AppDbContext> contextFactory,
    ILogger logger,
    ChromeManager chromeManager,
    ToFarmListPageCommand.Handler toFarmListPageCommand,
    StartActiveFarmlistCommand.Handler startActiveFarmlistCommand,
    StartAllFarmlistCommand.Handler startAllFarmlistCommand,
    SelectTargetsCommand.Handler selectTargetsCommand
    )
{
    public sealed class Task(AccountId accountId) : AccountTask(accountId)
    {
        protected override string TaskName => nameof(StartFarmListTask).Humanize();
    }

    private async ValueTask<Result> HandleAsync(Task task, CancellationToken cancellationToken)
    {
        var browser = chromeManager.Get(task.AccountId);
        Result result;
        result = await toFarmListPageCommand.HandleAsync(new(browser), cancellationToken);
        if (result.IsFailed) return result;

        if (UseStartAllButton(task.AccountId))
        {
            result = await startAllFarmlistCommand.HandleAsync(new(browser), cancellationToken);
            if (result.IsFailed) return result;
        }
        else
        {
            var farmLists = GetActiveFarms(task.AccountId);
            if (farmLists.Count == 0)
            {
                logger.Information("No farmlist is active");
                return Skip.Error;
            }

            var rules = GetRules(task.AccountId);
            foreach (var (farmList, name) in farmLists)
            {
                if (rules is not null)
                {
                    var selected = await selectTargetsCommand.HandleAsync(new(browser, farmList, name, rules), cancellationToken);
                    if (selected.IsFailed) return selected.ToResult();
                    // Without a tick the button would send to all of them
                    if (selected.Value == 0) continue;
                }

                result = await startActiveFarmlistCommand.HandleAsync(new(browser, [farmList]), cancellationToken);
                if (result.IsFailed) return result;
            }
        }

        return ReSchedule.Error(GetNextExecuteTime(task.AccountId));
    }

    private bool UseStartAllButton(AccountId accountId)
    {
        using var context = contextFactory.CreateDbContext();
        var useStartAllButton = context.BooleanByName(accountId, AccountSettingEnums.UseStartAllButton);
        return useStartAllButton;
    }

    /// <returns>Null while smart farming is off.</returns>
    private FarmRules? GetRules(AccountId accountId)
    {
        using var context = contextFactory.CreateDbContext();
        if (!context.BooleanByName(accountId, AccountSettingEnums.FarmSmart)) return null;
        return new(context.ByName(accountId, AccountSettingEnums.FarmMinBounty), TimeSpan.FromHours(context.ByName(accountId, AccountSettingEnums.FarmRestHours)));
    }

    private List<(FarmId Id, string Name)> GetActiveFarms(AccountId accountId)
    {
        using var context = contextFactory.CreateDbContext();
        var farmLists = context.FarmLists
            .Where(x => x.AccountId == accountId.Value)
            .Where(x => x.IsActive)
            .Select(x => new { x.Id, x.Name })
            .ToList();
        return [.. farmLists.Select(x => (new FarmId(x.Id), x.Name))];
    }

    private DateTime GetNextExecuteTime(AccountId accountId)
    {
        using var context = contextFactory.CreateDbContext();

        var seconds = context.ByName(
            accountId,
            AccountSettingEnums.FarmIntervalMin,
            AccountSettingEnums.FarmIntervalMax);
        var nextExecute = DateTime.Now.AddSeconds(seconds);
        return nextExecute;
    }
}