using System.Diagnostics;

namespace MainCore.Features.StartFarmList;

/// <summary>Ticks the targets of a farm list that are worth a raid now, and switches off those that cost troops.</summary>
[Handler]
public sealed partial class SelectTargetsCommand(ILogger logger, FarmMemory memory)
{
    public sealed record Command(IChromeBrowser Browser, FarmId FarmList, string ListName, FarmRules Rules) : ICommand
    {
        public string Name => $"{nameof(SelectTargetsCommand).Humanize()} [{ListName}]";
    }

    /// <returns>How many targets are ticked. The start button of the list sends to these only.</returns>
    private async ValueTask<Result<int>> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, farmList, listName, rules) = command;
        var page = browser.CurrentPage;

        var targets = await page.GetTargets(farmList);
        if (targets.Count == 0 && await page.GetExpandButton(farmList).CountAsync() > 0)
        {
            var opened = await browser.Click(page.GetExpandButton(farmList));
            if (opened.IsFailed) return opened;
            opened = await browser.Wait(page.GetTargetRows(farmList).First);
            if (opened.IsFailed) return opened;
            targets = await page.GetTargets(farmList);
        }

        var now = DateTime.Now;
        var choices = targets.Where(x => x.IsActive).ToDictionary(x => x.SlotId, x => rules.Choose(x, memory, now));

        foreach (var target in targets.Where(x => choices.GetValueOrDefault(x.SlotId) == FarmChoice.SwitchOff))
        {
            if (cancellationToken.IsCancellationRequested) return Cancel.Error;
            if (await SwitchOff(browser, farmList, target, cancellationToken))
            {
                memory.SetHandled(target.SlotId, target.Report);
                logger.Information("Switched off {Target} in {FarmList}: the last raid lost troops", target.Name, listName);
            }
            else logger.Warning("{Target} in {FarmList} lost troops, but it cannot be switched off. It is left out", target.Name, listName);
        }

        var wanted = choices.Where(x => x.Value == FarmChoice.Raid).Select(x => x.Key).ToHashSet();
        var result = await Tick(browser, farmList, wanted, cancellationToken);
        if (result.IsFailed) return result;

        logger.Information("{FarmList}: {Raid} to raid, {UnderWay} still under way, {Rest} resting, {Off} lost troops",
            listName, wanted.Count, Count(FarmChoice.UnderWay), Count(FarmChoice.Rest), Count(FarmChoice.SwitchOff));
        return wanted.Count;

        int Count(FarmChoice choice) => choices.Values.Count(x => x == choice);
    }

    private static async Task<bool> SwitchOff(IChromeBrowser browser, FarmId farmList, FarmTarget target, CancellationToken cancellationToken)
    {
        var page = browser.CurrentPage;
        if ((await browser.Click(page.GetTargetMenu(farmList, target.SlotId))).IsFailed) return false;
        if ((await browser.Wait(page.GetSwitchOffButton())).IsFailed) return false;
        if ((await browser.Click(page.GetSwitchOffButton())).IsFailed) return false;

        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < TimeSpan.FromSeconds(10))
        {
            if ((await page.GetTargets(farmList)).Any(x => x.SlotId == target.SlotId && !x.IsActive)) return true;
            await Task.Delay(250, cancellationToken);
        }
        return false;
    }

    /// <summary>Uses the box for all targets first when that needs fewer clicks.</summary>
    private static async Task<Result> Tick(IChromeBrowser browser, FarmId farmList, HashSet<int> wanted, CancellationToken cancellationToken)
    {
        var page = browser.CurrentPage;
        var targets = await page.GetTargets(farmList);
        if (wanted.Count > targets.Count / 2 && !targets.Exists(x => x.IsChecked))
        {
            var result = await browser.Click(page.GetAllTargetsBox(farmList));
            if (result.IsFailed) return result;
            targets = await page.GetTargets(farmList);
        }

        foreach (var target in targets.Where(x => x.IsChecked != wanted.Contains(x.SlotId)))
        {
            if (cancellationToken.IsCancellationRequested) return Cancel.Error;
            var result = await browser.Click(page.GetTargetBox(farmList, target.SlotId));
            if (result.IsFailed) return result;
        }

        targets = await page.GetTargets(farmList);
        // Never start with other targets than the chosen ones
        return wanted.SetEquals(targets.Where(x => x.IsChecked).Select(x => x.SlotId)) ? Result.Ok() : Retry.Error;
    }
}
