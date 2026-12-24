using System.Diagnostics;

namespace MainCore.Features.UseHeroItem;

/// <summary>
/// Puts on the best of the given helmets. Never stops the caller: training or an adventure goes on without the helmet.
/// </summary>
[Handler]
public sealed partial class WearHelmetCommand(HelmetTracker helmetTracker, ILogger logger)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <param name="VillageId">Only while the hero is in this village, null for any village.</param>
    public sealed record Command(IChromeBrowser Browser, HeroItemEnums[] Helmets, VillageId? VillageId) : ICommand
    {
        public string Name => "";
    }

    /// <returns>The helmet that was taken off, None when nothing changed or the hero wore none.</returns>
    private async ValueTask<HeroItemEnums> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, helmets, villageId) = command;
        if (helmets.Length == 0 || helmetTracker.IsNothingToDo(browser.AccountId, helmets)) return HeroItemEnums.None;

        try
        {
            return await Wear(browser, helmets, villageId, cancellationToken);
        }
        catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
        {
            logger.Warning("Cannot change the helmet: {Message}", ex.Message);
            return HeroItemEnums.None;
        }
    }

    private async Task<HeroItemEnums> Wear(IChromeBrowser browser, HeroItemEnums[] helmets, VillageId? villageId, CancellationToken cancellationToken)
    {
        if (await browser.CurrentPage.GetHeroVillage() is not { } heroVillage) return HeroItemEnums.None;
        if (villageId is { } wanted && wanted != heroVillage) return HeroItemEnums.None;

        var page = browser.CurrentPage;
        if (await page.GetLoadedInventory().CountAsync() == 0)
        {
            if ((await browser.Click(page.GetHeroAvatar())).IsFailed) return HeroItemEnums.None;
            if ((await browser.Wait(page.GetLoadedInventory())).IsFailed) return HeroItemEnums.None;
        }

        var (owned, worn) = await page.GetHelmets();
        helmetTracker.Set(browser.AccountId, owned, worn);

        var best = HelmetTracker.Best(owned, helmets);
        if (best == HeroItemEnums.None)
        {
            logger.Information("The hero has no fitting helmet ({Helmet})", helmets[0].Humanize());
            return HeroItemEnums.None;
        }
        if (best == worn) return HeroItemEnums.None;

        if ((await browser.Click(page.GetHelmetInBag(best).First)).IsFailed) return HeroItemEnums.None;

        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < Timeout)
        {
            var now = await page.GetHelmets();
            if (now.Worn == best)
            {
                helmetTracker.Set(browser.AccountId, now.Owned, now.Worn);
                logger.Information("The hero wears {Helmet} instead of {Previous}", best.Humanize(), worn.Humanize());
                return worn;
            }
            await Task.Delay(300, cancellationToken);
        }

        logger.Warning("Wearing {Helmet} is not confirmed", best.Humanize());
        return worn;
    }
}
