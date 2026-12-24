using MainCore.Features.Navigate;

namespace MainCore.Features.TransferResource;

/// <summary>Switches to the village and opens a fresh "Send resources" form in its Marketplace.</summary>
[Handler]
public sealed partial class OpenSendResourcesCommand(
    SwitchVillageCommand.Handler switchVillageCommand,
    ToBuildingByTypeCommand.Handler toBuildingCommand)
{
    public sealed record Command(IChromeBrowser Browser, VillageId VillageId) : ICommand
    {
        public string Name => nameof(OpenSendResourcesCommand).Humanize();
    }

    private async ValueTask<Result> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, villageId) = command;

        var result = await switchVillageCommand.HandleAsync(new(browser, villageId), cancellationToken);
        if (result.IsFailed) return result;

        result = await browser.Wait(browser.CurrentPage.GetVillageNode(villageId), Parser.TabActiveExpression);
        if (result.IsFailed) return result;

        result = await toBuildingCommand.HandleAsync(new(browser, BuildingEnums.Marketplace), cancellationToken);
        if (result.IsFailed) return result;

        result = await browser.Click(browser.CurrentPage.GetSendResourcesTab());
        if (result.IsFailed) return result;

        return await browser.Wait(browser.CurrentPage.GetSendResourcesForm());
    }
}
