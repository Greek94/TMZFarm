using MainCore.Features.Login;

namespace MainCore.Features.CheckAttack;

/// <summary>
/// Reloads the page so the village list is fresh. The attacks themselves are read by
/// UpdateAccountInfoCommand, which runs after every task.
/// </summary>
[Handler]
public sealed partial class CheckAttackTask(
    IDbContextFactory<AppDbContext> contextFactory,
    ChromeManager chromeManager)
{
    public sealed class Task(AccountId accountId) : AccountTask(accountId)
    {
        protected override string TaskName => nameof(CheckAttackTask).Humanize();
    }

    private async ValueTask<Result> HandleAsync(Task task, CancellationToken cancellationToken)
    {
        using var context = contextFactory.CreateDbContext();
        if (!context.IsAttackAlertEnable(task.AccountId)) return Skip.Error;

        var browser = chromeManager.Get(task.AccountId);
        var result = await browser.Refresh();
        if (result.IsFailed) return result;

        // Logged out: run again right away, so the account logs in instead of staying blind.
        if (!await browser.CurrentPage.IsIngamePage()) return ReSchedule.Error(DateTime.Now.AddSeconds(1));

        return ReSchedule.Error(context.GetNextAttackCheck(task.AccountId));
    }
}
