using System.Diagnostics;

namespace MainCore.Features.AddFarm;

public static class SlotExtension
{
    private const int Timeout = 10_000;

    /// <summary>Saves the village whose details are open to the farm list.</summary>
    /// <returns>False when a farm list of the account has it already.</returns>
    /// <exception cref="TimeoutException">The page did not answer as expected.</exception>
    public static async Task<bool> AddOpenVillage(this IChromeBrowser browser, IPage page, FarmListInfo farmList, int x, int y, CancellationToken cancellationToken)
    {
        await page.GetFarmListOptions().First.WaitForAsync(new() { Timeout = Timeout });
        if (await page.GetKnownFarm().CountAsync() > 0)
        {
            browser.Logger?.Information("({X}|{Y}) is in a farm list already", x, y);
            return false;
        }

        await browser.ClickOrThrow(page.GetFarmListOptions().First);
        var form = page.GetSlotForm();
        var lists = form.Locator("select[name='listId']");
        await lists.WaitForAsync(new() { Timeout = Timeout });
        await lists.SelectOptionAsync($"{farmList.Id}", new() { Timeout = Timeout });
        await Task.Delay(Random.Shared.Next(700, 1400), cancellationToken);

        // The troops come from the default of the list
        var isFilled = await form.Locator("input[name='x']").InputValueAsync() == $"{x}"
            && await form.Locator("input[name='y']").InputValueAsync() == $"{y}"
            && await form.Locator("input.unitAmount").EvaluateAllAsync<bool>("inputs => inputs.some(input => Number(input.value) > 0)");
        if (!isFilled) throw new TimeoutException($"the form of ({x}|{y}) has no troops or other coordinates");

        await browser.ClickOrThrow(form.Locator("button.save"));
        var watch = Stopwatch.StartNew();
        while (await form.CountAsync() > 0)
        {
            if (watch.ElapsedMilliseconds > Timeout) throw new TimeoutException($"saving ({x}|{y}) is not confirmed");
            await Task.Delay(250, cancellationToken);
        }
        return true;
    }

    public static async Task ClickOrThrow(this IChromeBrowser browser, ILocator locator)
    {
        if ((await browser.Click(locator)).IsFailed) throw new TimeoutException("a button cannot be clicked");
    }

    public static void SaveSetting(this AppDbContext context, AccountId accountId, AccountSettingEnums setting, int value)
        => context.AccountsSetting
            .Where(x => x.AccountId == accountId.Value && x.Setting == setting)
            .ExecuteUpdate(x => x.SetProperty(x => x.Value, value));
}
