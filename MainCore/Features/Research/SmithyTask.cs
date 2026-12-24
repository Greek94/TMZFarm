using MainCore.Features.Navigate;
using MainCore.Features.Settle;

namespace MainCore.Features.Research;

/// <summary>Improves the chosen troops one at a time, the lowest level first, up to their target level.</summary>
[Handler]
public sealed partial class SmithyTask(
    ChromeManager chromeManager,
    IDbContextFactory<AppDbContext> contextFactory,
    ILogger logger,
    ToBuildingByTypeCommand.Handler toBuildingCommand,
    StartResearchCommand.Handler startResearchCommand,
    SettlerReserve settlerReserve)
{
    public sealed class Task(AccountId accountId, VillageId villageId) : VillageTask(accountId, villageId)
    {
        protected override string TaskName => nameof(SmithyTask).Humanize();
    }

    private async ValueTask<Result> HandleAsync(Task task, CancellationToken cancellationToken)
    {
        using var context = contextFactory.CreateDbContext();
        if (!context.BooleanByName(task.VillageId, VillageSettingEnums.SmithyEnable)) return Skip.Error;
        if (settlerReserve.Hold(task.VillageId, logger) is { } hold) return hold;

        var targets = context.GetSmithyTargets(task.VillageId);
        if (targets.Count == 0)
        {
            Disable(context, task.VillageId, "no troop is chosen");
            return Skip.Error;
        }

        var browser = chromeManager.Get(task.AccountId);
        var result = await toBuildingCommand.HandleAsync(new(browser, BuildingEnums.Smithy), cancellationToken);
        if (result.HasError<MissingBuilding>())
        {
            Disable(context, task.VillageId, "there is no Smithy");
            return Skip.Error;
        }
        if (result.IsFailed) return result;

        var page = browser.CurrentPage;
        var running = await page.GetRunningResearches();
        if (running.Count == 0)
        {
            var levels = await GetLevels(page, targets);
            if (levels.Count == targets.Count && levels.All(x => x.Level >= targets[x.Troop]))
            {
                Disable(context, task.VillageId, "all chosen troops reached their level");
                return Skip.Error;
            }

            var next = await Choose(page, targets, levels);
            if (next is null)
            {
                logger.Information("Cannot improve any chosen troop now (resources, research or Smithy level)");
                return ReSchedule.Error(ResearchSchedule.Retry());
            }

            var (troop, level) = next.Value;
            if (!await startResearchCommand.HandleAsync(new(browser, page.GetImproveButton(troop), $"{troop} {level + 1}"), cancellationToken))
            {
                logger.Warning("Improving {Troop} is not confirmed", troop);
                return ReSchedule.Error(ResearchSchedule.Retry());
            }

            logger.Information("Improving {Troop} to level {Level} (target {Target})", troop, level + 1, targets[troop]);
            running = await page.GetRunningResearches();
        }

        return ReSchedule.Error(ResearchSchedule.After(running));
    }

    public static async Task<List<(TroopEnums Troop, int Level)>> GetLevels(IPage page, Dictionary<TroopEnums, int> targets)
    {
        var levels = new List<(TroopEnums, int)>();
        foreach (var troop in targets.Keys)
        {
            if (await page.GetImproveLevel(troop) is { } level) levels.Add((troop, level));
        }
        return levels;
    }

    public static async Task<(TroopEnums Troop, int Level)?> Choose(IPage page, Dictionary<TroopEnums, int> targets, List<(TroopEnums Troop, int Level)> levels)
    {
        foreach (var item in levels.Where(x => x.Level < targets[x.Troop]).OrderBy(x => x.Level))
        {
            if (await page.GetImproveButton(item.Troop).CountAsync() > 0) return item;
        }
        return null;
    }

    private void Disable(AppDbContext context, VillageId villageId, string reason)
    {
        logger.Warning("Disable Smithy for this village: {Reason}", reason);
        context.SaveVillageSetting(villageId, new() { [VillageSettingEnums.SmithyEnable] = 0 });
    }
}
