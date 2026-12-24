using System.Text.Json;

using MainCore.Features.CheckAttack;
using MainCore.Features.Login;

namespace MainCore.Features.Update;

public class AccountInfoDto
{
    public int Tribe { get; set; }
    public int Gold { get; set; }
    public int Silver { get; set; }
    public bool HasPlusAccount { get; set; } = false;
}

public class VillageDto
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public bool IsActive { get; set; }
    public bool IsUnderAttack { get; set; }

    /// <summary>Null when the page does not tell.</summary>
    public int? IncomingAttacks { get; set; }
}

[Handler]
public sealed partial class UpdateAccountInfoCommand(
    IDbContextFactory<AppDbContext> contextFactory,
    RxQueue rxQueue,
    TaskManager taskManager,
    AttackTracker attackTracker,
    DefaultTemplatePathStore defaultTemplatePathStore)
{
    public sealed record Command(IChromeBrowser Browser) : IBrowserCommand
    {
        public string Name => "";
    }

    private async ValueTask HandleAsync(Command command)
    {
        var (browser, accountId) = command;

        // Another avatar's villages would replace the ones of this account
        if (!await browser.CurrentPage.IsPlayingAvatar(GetSitterAvatar(accountId))) return;

        var (accountInfo, villageDtos) = await browser.CurrentPage.GetAccountData();
        UpdateAccountInfo(accountId, accountInfo);

        if (villageDtos.Count > 0)
        {
            UpdateVillageList(accountId, villageDtos);
            rxQueue.Enqueue(new VillagesModified(accountId));
            CheckAttacks(browser, accountId, villageDtos);
        }
    }

    private string? GetSitterAvatar(AccountId accountId)
    {
        using var context = contextFactory.CreateDbContext();
        return context.GetSitterAvatar(accountId);
    }

    private void CheckAttacks(IChromeBrowser browser, AccountId accountId, List<VillageDto> dtos)
    {
        using var context = contextFactory.CreateDbContext();

        var watchedIds = context.Villages
            .Where(x => x.AccountId == accountId.Value)
            .Where(x => x.VillageSetting.Any(s => s.Setting == VillageSettingEnums.AttackAlertEnable && s.Value != 0))
            .Select(x => x.Id)
            .ToHashSet();

        foreach (var dto in dtos)
        {
            var villageId = new VillageId(dto.Id);
            if (!watchedIds.Contains(dto.Id))
            {
                attackTracker.Forget(accountId, villageId);
                continue;
            }

            if (dto.IncomingAttacks is not int incomingAttacks) continue;

            var newAttacks = attackTracker.Update(accountId, villageId, incomingAttacks);
            if (newAttacks == 0) continue;

            browser.Logger.Warning("ATTACK ALERT: {VillageName} has {NewAttacks} new incoming attack(s), {IncomingAttacks} in total", dto.Name, newAttacks, incomingAttacks);

            var accountName = context.Accounts
                .Where(x => x.Id == accountId.Value)
                .Select(x => x.Username)
                .FirstOrDefault() ?? "";
            var playSound = context.BooleanByName(accountId, AccountSettingEnums.AttackAlertSound);
            rxQueue.Enqueue(new AttackDetected(accountName, dto.Name, newAttacks, incomingAttacks, playSound));
        }

        if (watchedIds.Count > 0 && !taskManager.IsExist<CheckAttackTask.Task>(accountId))
        {
            taskManager.Add(new CheckAttackTask.Task(accountId) { ExecuteAt = context.GetNextAttackCheck(accountId) });
        }
    }

    private void UpdateAccountInfo(AccountId accountId, AccountInfoDto accountInfo)
    {
        using var context = contextFactory.CreateDbContext();
        var dbAccountInfo = context.AccountsInfo
                       .FirstOrDefault(x => x.AccountId == accountId.Value);

        if (dbAccountInfo is null)
        {
            dbAccountInfo = new AccountInfo()
            {
                AccountId = accountId.Value,
                Gold = accountInfo.Gold,
                Silver = accountInfo.Silver,
                HasPlusAccount = accountInfo.HasPlusAccount,
                Tribe = (TribeEnums)accountInfo.Tribe
            };
            context.Add(dbAccountInfo);
        }
        else
        {
            dbAccountInfo.Gold = accountInfo.Gold;
            dbAccountInfo.Silver = accountInfo.Silver;
            dbAccountInfo.HasPlusAccount = accountInfo.HasPlusAccount;
            dbAccountInfo.Tribe = (TribeEnums)accountInfo.Tribe;
        }
        context.SaveChanges();
    }

    private void UpdateVillageList(AccountId accountId, List<VillageDto> dtos)
    {
        using var context = contextFactory.CreateDbContext();

        var dtoIds = dtos.Select(x => x.Id).ToList();

        context.Villages
            .Where(x => x.AccountId == accountId.Value && !dtoIds.Contains(x.Id))
            .ExecuteDelete();

        var villagesToUpdate = context.Villages
            .Where(x => x.AccountId == accountId.Value && dtoIds.Contains(x.Id))
            .ToList();

        foreach (var village in villagesToUpdate)
        {
            var dto = dtos.First(x => x.Id == village.Id);

            village.Name = dto.Name;
            village.X = dto.X;
            village.Y = dto.Y;
            village.IsActive = dto.IsActive;
            village.IsUnderAttack = dto.IsUnderAttack;
        }

        var existingIds = villagesToUpdate.Select(v => v.Id).ToHashSet();
        var newDtos = dtos.Where(x => !existingIds.Contains(x.Id)).ToList();

        foreach (var dto in newDtos)
        {
            var newVillage = new Village()
            {
                Id = dto.Id,
                AccountId = accountId.Value,
                Name = dto.Name,
                X = dto.X,
                Y = dto.Y,
                IsActive = dto.IsActive,
                IsUnderAttack = dto.IsUnderAttack
            };

            context.Villages.Add(newVillage);
        }

        context.SaveChanges();

        if (newDtos.Count > 0)
        {
            var templateSettings = GetVillageSettingTemplate();
            foreach (var villageId in newDtos.Select(x => new VillageId(x.Id)))
            {
                context.FillVillageSettings(accountId, villageId);
            }

            context.SaveChanges();

            foreach (var villageId in newDtos.Select(x => new VillageId(x.Id)))
            {
                context.SaveVillageSetting(villageId, templateSettings);
            }

            var enableAutoLoadVillageBuilding = context.BooleanByName(accountId, AccountSettingEnums.EnableAutoLoadVillageBuilding);
            if (enableAutoLoadVillageBuilding)
            {
                foreach (var villageId in newDtos.Select(x => new VillageId(x.Id)))
                {
                    taskManager.Add<UpdateBuildingTask.Task>(new(accountId, villageId));
                }
            }
        }
    }

    private Dictionary<VillageSettingEnums, int> GetVillageSettingTemplate()
    {
        var path = defaultTemplatePathStore.Get().VillageSettingsPath;
        if (string.IsNullOrWhiteSpace(path)) return [];
        if (!File.Exists(path)) return [];
        try
        {
            var jsonString = File.ReadAllText(path);
            var settings = JsonSerializer.Deserialize<Dictionary<VillageSettingEnums, int>>(jsonString);
            if (settings is null) return [];
            settings.Remove(VillageSettingEnums.Tribe);
            // A demolition belongs to one village and is never copied
            settings.Remove(VillageSettingEnums.DemolishMode);
            return settings;
        }
        catch
        {
            return [];
        }
    }
}