using System.Diagnostics;

using MainCore.Features.Navigate;

namespace MainCore.Features.TransferResource;

/// <summary>
/// Fills the open form and presses "Send resources" once, never twice.
/// Returns when the shipment arrives, or null when nothing was sent.
/// </summary>
[Handler]
public sealed partial class SendResourcesCommand(ILogger logger)
{
    public sealed record Command(IChromeBrowser Browser, Shipment Shipment, bool PreviewOnly) : ICommand
    {
        public string Name => $"{nameof(SendResourcesCommand).Humanize()} [{Shipment.From.Name} -> {Shipment.To.Name}]";
    }

    private async ValueTask<DateTime?> HandleAsync(Command command, CancellationToken cancellationToken)
    {
        var (browser, (from, to, amount), previewOnly) = command;
        var page = browser.CurrentPage;

        (string Name, long Value)[] inputs =
        [
            ("lumber", amount.Wood),
            ("clay", amount.Clay),
            ("iron", amount.Iron),
            ("crop", amount.Crop),
            ("x", to.X),
            ("y", to.Y),
        ];
        foreach (var (name, value) in inputs)
        {
            var result = await browser.Input(page.GetSendInput(name), $"{value}");
            if (result.IsFailed) return null;
        }

        // The game looks the village up when the field loses focus
        await page.GetSendInput("y").BlurAsync();

        TimeSpan? found = null;
        await WaitUntil(
            async () => (found = await page.GetSendDuration()) is not null && await page.GetSendButton().CountAsync() > 0,
            TimeSpan.FromSeconds(10),
            cancellationToken);
        if (found is not { } duration || await page.GetSendButton().CountAsync() == 0)
        {
            logger.Warning("Cannot send to {Village} ({X}|{Y}): the game does not accept the form", to.Name, to.X, to.Y);
            return null;
        }

        var total = await page.GetSendTotal();
        if (total != amount.Total || !await page.GetVillageNode(from.Id).IsActive())
        {
            logger.Warning("Not sent to {Village}: the form shows {Total} instead of {Expected}, or another village is open", to.Name, total, amount.Total);
            return null;
        }

        if (previewOnly)
        {
            logger.Information("PREVIEW, not sent: {Amount} from {From} to {To} ({Duration})", amount, from.Name, to.Name, duration);
            return DateTime.Now.Add(duration);
        }

        var before = await page.GetOutgoingDeliveries();
        var click = await browser.Click(page.GetSendButton().First);
        var arrival = DateTime.Now.Add(duration);

        var confirmed = click.IsSuccess
            && await WaitUntil(async () => await page.GetOutgoingDeliveries() > before, TimeSpan.FromSeconds(15), cancellationToken);
        if (confirmed)
        {
            logger.Information("Sent {Amount} from {From} to {To}, arrives {Arrival:HH:mm}", amount, from.Name, to.Name, arrival);
        }
        else
        {
            // It may have been sent: count it as sent, so it is not sent again
            logger.Warning("Sending {Amount} from {From} to {To} is not confirmed. It will not be repeated", amount, from.Name, to.Name);
        }

        return arrival;
    }

    private static async Task<bool> WaitUntil(Func<Task<bool>> condition, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var watch = Stopwatch.StartNew();
        while (!await condition())
        {
            if (watch.Elapsed >= timeout) return false;
            await Task.Delay(300, cancellationToken);
        }
        return true;
    }
}
