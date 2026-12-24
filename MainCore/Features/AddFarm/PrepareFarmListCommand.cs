namespace MainCore.Features.AddFarm;

/// <summary>On the farm list page: finds a list of the village with room, or creates the next one.</summary>
[Handler]
public sealed partial class PrepareFarmListCommand(ILogger logger)
{
    public sealed record Command(IChromeBrowser Browser, VillageId VillageId, string VillageName, int Troop, int Amount, string Prefix = FarmListRules.Prefix) : ICommand
    {
        public string Name => nameof(PrepareFarmListCommand).Humanize();
    }

    /// <returns>Fails with <see cref="Skip"/> when the account may not have another list.</returns>
    private async ValueTask<Result<FarmListInfo>> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, villageId, villageName, troop, amount, prefix) = command;
        var page = browser.CurrentPage;

        var lists = await page.GetFarmLists();
        if (FarmListRules.FindFree(lists, villageName, prefix) is { } free) return free;

        var (count, max) = await page.GetFarmListLimit();
        if (!FarmListRules.CanCreate(count, max))
        {
            logger.Warning("All farm lists are full and the account may not have more than {Max}", max);
            return Skip.Error;
        }

        var name = FarmListRules.GetNewName(lists, prefix);
        var result = await browser.Click(page.GetCreateListButton());
        if (result.IsFailed) return result;
        var form = page.GetCreateListForm();
        result = await browser.Input(form.Locator("input[name='listName']"), name);
        if (result.IsFailed) return result;
        await form.Locator("select[name='villageId']").SelectOptionAsync($"{villageId}");
        result = await browser.Input(form.Locator($"input[name='t{troop}']"), $"{amount}");
        if (result.IsFailed) return result;
        result = await browser.Click(form.Locator("button.save"));
        if (result.IsFailed) return result;

        for (var i = 0; i < 30; i++)
        {
            await Task.Delay(500, cancellationToken);
            lists = await page.GetFarmLists();
            if (lists.Find(x => x.Village == villageName && x.Name == name) is { } created)
            {
                logger.Information("Created farm list {Name} in {Village}", name, villageName);
                return created;
            }
        }

        logger.Warning("Creating farm list {Name} is not confirmed", name);
        return Stop.Error;
    }
}
