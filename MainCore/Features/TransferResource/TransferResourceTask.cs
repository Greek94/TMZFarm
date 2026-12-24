using MainCore.Features.Navigate;
using MainCore.Features.Settle;
using MainCore.Features.Update;

namespace MainCore.Features.TransferResource;

/// <summary>One round of sending resources between the villages of the account. Merchants only, never gold.</summary>
[Handler]
public sealed partial class TransferResourceTask(
    IDbContextFactory<AppDbContext> contextFactory,
    ILogger logger,
    ChromeManager chromeManager,
    TransferTracker transferTracker,
    SwitchVillageCommand.Handler switchVillageCommand,
    OpenSendResourcesCommand.Handler openSendResourcesCommand,
    SendResourcesCommand.Handler sendResourcesCommand,
    SettlerReserve settlerReserve)
{
    public sealed class Task(AccountId accountId) : AccountTask(accountId)
    {
        protected override string TaskName => nameof(TransferResourceTask).Humanize();
    }

    private sealed record Round(IChromeBrowser Browser, TransferTracker Tracker, bool PreviewOnly);

    private async ValueTask<Result> HandleAsync(Task task, CancellationToken cancellationToken)
    {
        using var context = contextFactory.CreateDbContext();
        if (!context.IsTransferResourceEnable(task.AccountId)) return Skip.Error;

        var previewOnly = context.BooleanByName(task.AccountId, AccountSettingEnums.TransferPreviewOnly);
        var threshold = context.ByName(task.AccountId, AccountSettingEnums.TransferBalanceThreshold);
        var includeCrop = context.BooleanByName(task.AccountId, AccountSettingEnums.TransferBalanceCrop);
        // Previews must not count as shipments of the next real round
        var round = new Round(chromeManager.Get(task.AccountId), previewOnly ? new() : transferTracker, previewOnly);

        // A village that saves for a settler may receive, but not send
        var villages = context.GetTransferVillages(task.AccountId)
            .Where(x => x.Role == TransferRoleEnums.Receiver || !settlerReserve.IsSaving(x.Id, DateTime.Now))
            .ToList();
        for (var i = 0; i < villages.Count; i++)
        {
            var result = await switchVillageCommand.HandleAsync(new(round.Browser, villages[i].Id), cancellationToken);
            if (result.IsFailed) return result;
            result = await round.Browser.Wait(round.Browser.CurrentPage.GetVillageNode(villages[i].Id), Parser.TabActiveExpression);
            if (result.IsFailed) return result;

            villages[i] = await ReadStock(round.Browser, villages[i]);
        }

        var receivers = villages.Where(x => x.Role == TransferRoleEnums.Receiver).ToList();
        foreach (var supplier in villages.Where(x => x.Role == TransferRoleEnums.Supplier))
        {
            var result = await Supply(round, supplier, receivers, cancellationToken);
            if (result.IsFailed) return result;
        }

        var group = villages.Where(x => x.Role == TransferRoleEnums.Balance).Select(x => WithIncoming(round, x)).ToList();
        var shipments = TransferPlanner.Balance(group, threshold, includeCrop);
        if (group.Count > 0 && shipments.Count == 0) logger.Information("Balance villages do not differ by more than {Threshold}%", threshold);
        foreach (var shipment in shipments)
        {
            var result = await Balance(round, shipment, cancellationToken);
            if (result.IsFailed) return result;
        }

        return ReSchedule.Error(context.GetNextTransfer(task.AccountId));
    }

    /// <summary>One shipment per receiver, emptiest first, while there are merchants and surplus.</summary>
    private async Task<Result> Supply(Round round, TransferVillage supplier, List<TransferVillage> receivers, CancellationToken cancellationToken)
    {
        var waiting = receivers.ToList();
        // A preview sends nothing, so the page keeps showing the full stock and all merchants
        var previewed = default(ResourceAmount);
        var previewedMerchants = 0L;

        while (waiting.Count > 0)
        {
            var targets = waiting.Select(x => WithIncoming(round, x)).ToList();
            if (TransferPlanner.Supply(supplier with { Stock = supplier.Stock - previewed }, targets, long.MaxValue) is null)
            {
                if (waiting.Count == receivers.Count) logger.Information("{Village} has nothing to send", supplier.Name);
                break;
            }

            var result = await openSendResourcesCommand.HandleAsync(new(round.Browser, supplier.Id), cancellationToken);
            if (result.HasError<MissingBuilding>()) break;
            if (result.IsFailed) return result;

            supplier = await ReadStock(round.Browser, supplier);
            var (merchants, capacity) = await round.Browser.CurrentPage.GetMerchants();
            var shipment = TransferPlanner.Supply(supplier with { Stock = supplier.Stock - previewed }, targets, (merchants - previewedMerchants) * capacity);
            if (shipment is null)
            {
                logger.Information("{Village} cannot send more now, {Merchants} merchants are free", supplier.Name, merchants);
                break;
            }

            var arrival = await sendResourcesCommand.HandleAsync(new(round.Browser, shipment, round.PreviewOnly), cancellationToken);
            waiting.RemoveAll(x => x.Id == shipment.To.Id);
            if (arrival is null) continue;

            round.Tracker.Add(shipment.To.Id, arrival.Value, shipment.Amount);
            if (round.PreviewOnly)
            {
                previewed += shipment.Amount;
                previewedMerchants += (shipment.Amount.Total + capacity - 1) / capacity;
            }
        }

        return Result.Ok();
    }

    private async Task<Result> Balance(Round round, Shipment shipment, CancellationToken cancellationToken)
    {
        var result = await openSendResourcesCommand.HandleAsync(new(round.Browser, shipment.From.Id), cancellationToken);
        if (result.HasError<MissingBuilding>()) return Result.Ok();
        if (result.IsFailed) return result;

        var from = await ReadStock(round.Browser, shipment.From);
        var (merchants, capacity) = await round.Browser.CurrentPage.GetMerchants();
        if (TransferPlanner.Fit(shipment.Amount.Min(from.Stock), merchants * capacity) is not { } amount)
        {
            logger.Information("{Village} cannot send now, {Merchants} merchants are free", from.Name, merchants);
            return Result.Ok();
        }

        var arrival = await sendResourcesCommand.HandleAsync(new(round.Browser, shipment with { Amount = amount }, round.PreviewOnly), cancellationToken);
        if (arrival is not null) round.Tracker.Add(shipment.To.Id, arrival.Value, amount);
        return Result.Ok();
    }

    private static TransferVillage WithIncoming(Round round, TransferVillage village)
        => village with { Incoming = round.Tracker.GetIncoming(village.Id) };

    private static async Task<TransferVillage> ReadStock(IChromeBrowser browser, TransferVillage village)
    {
        var storage = await UpdateStorageCommand.GetData(browser.CurrentPage);
        return village with
        {
            Stock = new(storage.Wood, storage.Clay, storage.Iron, storage.Crop),
            Warehouse = storage.Warehouse,
            Granary = storage.Granary,
        };
    }
}
