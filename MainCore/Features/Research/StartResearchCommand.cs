using System.Diagnostics;

namespace MainCore.Features.Research;

/// <summary>Presses a button of the open Town Hall or Smithy once and tells whether something new is running.</summary>
[Handler]
public static partial class StartResearchCommand
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public sealed record Command(IChromeBrowser Browser, ILocator Button, string What) : ICommand
    {
        public string Name => $"{nameof(StartResearchCommand).Humanize()} [{What}]";
    }

    private static async ValueTask<bool> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, button, _) = command;

        var before = (await browser.CurrentPage.GetRunningResearches()).Count;
        var result = await browser.Click(button.First);
        if (result.IsFailed) return false;

        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < Timeout)
        {
            try
            {
                if ((await browser.CurrentPage.GetRunningResearches()).Count > before) return true;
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
