using System.Text.Json;

using MainCore.Features.Login;
using MainCore.Features.Navigate;
using MainCore.Features.Update;

namespace MainCore.Features.Demolish;

/// <summary>Takes one chosen building down, level by level, until the target. Turns itself off afterwards.</summary>
[Handler]
public sealed partial class DemolishTask(
    ChromeManager chromeManager,
    IDbContextFactory<AppDbContext> contextFactory,
    ILogger logger,
    ToDorfCommand.Handler toDorfCommand,
    UpdateBuildingCommand.Handler updateBuildingCommand,
    ToBuildingByLocationCommand.Handler toBuildingCommand,
    DemolishCommand.Handler demolishCommand)
{
    public const int MainBuildingLevel = 10;

    public sealed class Task(AccountId accountId, VillageId villageId) : VillageTask(accountId, villageId)
    {
        protected override string TaskName => nameof(DemolishTask).Humanize();
    }

    private async ValueTask<Result> HandleAsync(Task task, CancellationToken cancellationToken)
    {
        using var context = contextFactory.CreateDbContext();
        var villageId = task.VillageId;
        if (!context.IsDemolishEnable(villageId)) return Skip.Error;

        if (context.GetSitterAvatar(task.AccountId) is not null)
        {
            logger.Warning("The game does not let a sitter demolish buildings");
            return TurnOff(context, villageId);
        }

        var browser = chromeManager.Get(task.AccountId);
        var result = await toDorfCommand.HandleAsync(new(browser, 2), cancellationToken);
        if (result.IsFailed) return result;
        await updateBuildingCommand.HandleAsync(new(browser, villageId), cancellationToken);

        var location = context.ByName(villageId, VillageSettingEnums.DemolishLocation);
        var type = (BuildingEnums)context.ByName(villageId, VillageSettingEnums.DemolishType);
        var target = context.ByName(villageId, VillageSettingEnums.DemolishLevel);

        var buildings = context.Buildings.AsNoTracking().Where(x => x.VillageId == villageId.Value).ToList();
        var building = buildings.FirstOrDefault(x => x.Location == location);
        if (building is null)
        {
            logger.Warning("Slot {Location} cannot be read", location);
            return Later(30, 60);
        }

        var isEmpty = building.Type == BuildingEnums.Site;
        if (!isEmpty && building.Type != type)
        {
            logger.Warning("Slot {Location} has {Building} instead of {Expected}: nothing is demolished", location, building.Type, type);
            return TurnOff(context, villageId);
        }

        if (isEmpty || building.Level <= target)
        {
            logger.Information("{Building} in slot {Location} is at level {Level}: demolishing is done", type, location, isEmpty ? 0 : building.Level);
            return TurnOff(context, villageId);
        }

        if (IsInBuildQueue(context, villageId, location, target))
        {
            logger.Warning("{Building} in slot {Location} is also in the build queue: nothing is demolished", type, location);
            return Later(30, 60);
        }

        var mainBuilding = buildings.FirstOrDefault(x => x.Type == BuildingEnums.MainBuilding);
        if (mainBuilding is null || mainBuilding.Level < MainBuildingLevel)
        {
            logger.Warning("Demolishing needs Main Building level {Needed}, it is {Level}", MainBuildingLevel, mainBuilding?.Level ?? 0);
            return Later(120, 240);
        }

        result = await toBuildingCommand.HandleAsync(new(browser, mainBuilding.Location), cancellationToken);
        if (result.IsFailed) return result;

        var page = browser.CurrentPage;
        if (await page.GetDemolishForm().CountAsync() == 0)
        {
            logger.Information("The demolish form is hidden, a demolition is probably running");
            return Later(5, 10);
        }

        if (await page.GetDemolishLevel(location) != building.Level || await page.GetDemolishButton().CountAsync() != 1)
        {
            logger.Warning("The game does not offer slot {Location} at level {Level}", location, building.Level);
            return Later(30, 60);
        }

        if (context.ByName(villageId, VillageSettingEnums.DemolishMode) != (int)DemolishModeEnums.Demolish)
        {
            logger.Information("Preview: {Building} in slot {Location} would go from level {Level} to {Next}, target {Target}", type, location, building.Level, building.Level - 1, target);
            return Later(60, 120);
        }

        if (await demolishCommand.HandleAsync(new(browser, location, building.Level), cancellationToken))
        {
            logger.Information("Demolishing {Building} in slot {Location} from level {Level} to {Next}, target {Target}", type, location, building.Level, building.Level - 1, target);
        }
        else
        {
            logger.Warning("Demolishing {Building} in slot {Location} is not confirmed", type, location);
        }
        return Later(5, 10);
    }

    /// <summary>The builder would raise again what is taken down here.</summary>
    public static bool IsInBuildQueue(AppDbContext context, VillageId villageId, int location, int target)
        => context.Jobs
            .Where(x => x.VillageId == villageId.Value && x.Type == JobTypeEnums.NormalBuild)
            .Select(x => x.Content)
            .AsEnumerable()
            .Select(x => JsonSerializer.Deserialize<NormalBuildPlan>(x))
            .Any(x => x.Location == location && x.Level > target);

    private static Result TurnOff(AppDbContext context, VillageId villageId)
    {
        context.SaveVillageSetting(villageId, new() { [VillageSettingEnums.DemolishMode] = (int)DemolishModeEnums.None });
        return Skip.Error;
    }

    private static Result Later(int minMinutes, int maxMinutes)
        => ReSchedule.Error(DateTime.Now.AddMinutes(Random.Shared.Next(minMinutes, maxMinutes + 1)));
}
