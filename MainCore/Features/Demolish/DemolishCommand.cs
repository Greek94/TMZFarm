using System.Diagnostics;

using MainCore.Features.Login;

namespace MainCore.Features.Demolish;

/// <summary>Chooses the slot in the open Main Building and presses the green button once: one level down.</summary>
[Handler]
public static partial class DemolishCommand
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public sealed record Command(IChromeBrowser Browser, int Location, int Level) : ICommand
    {
        public string Name => $"{nameof(DemolishCommand).Humanize()} [{Location}]";
    }

    /// <returns>Whether the game shows that a demolition is running.</returns>
    private static async ValueTask<bool> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, location, level) = command;
        var page = browser.CurrentPage;

        var select = page.GetDemolishSelect();
        await select.SelectOptionAsync(location.ToString());

        // Last look before something that cannot be undone
        if (await select.InputValueAsync() != location.ToString() || await page.GetDemolishLevel(location) != level) return false;

        var result = await browser.Click(page.GetDemolishButton());
        if (result.IsFailed) return false;

        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < Timeout)
        {
            try
            {
                if (await browser.CurrentPage.IsIngamePage() && await browser.CurrentPage.GetDemolishForm().CountAsync() == 0) return true;
            }
            catch (PlaywrightException)
            {
                // The button reloads the page
            }
            await Task.Delay(300, cancellationToken);
        }
        return false;
    }
}
