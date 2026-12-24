using System.Collections.Frozen;

using MainCore.Features.TransferResource;

namespace MainCore.Shared.Tasks;

public static class TaskSettingExtension
{
    public static bool IsStartAdventureEnable(this AppDbContext context, AccountId accountId)
    {
        return context.BooleanByName(accountId, AccountSettingEnums.EnableAutoStartAdventure);
    }

    public static bool IsDailyQuestEnable(this AppDbContext context, AccountId accountId)
    {
        return context.BooleanByName(accountId, AccountSettingEnums.EnableAutoClaimDailyQuest);
    }

    public static bool IsSetHeroPointEnable(this AppDbContext context, AccountId accountId)
    {
        return context.BooleanByName(accountId, AccountSettingEnums.EnableAutoSetHeroPoint);
    }

    public static bool IsProductionBonusEnable(this AppDbContext context, AccountId accountId)
    {
        return context.BooleanByName(accountId, AccountSettingEnums.EnableAutoProductionBonus);
    }

    /// <summary>True while there are villages left to add to the farm lists.</summary>
    public static bool IsAddFarmEnable(this AppDbContext context, AccountId accountId)
    {
        return context.AccountsSetting.Any(x => x.AccountId == accountId.Value && x.Setting == AccountSettingEnums.FarmAddRemaining && x.Value > 0);
    }

    /// <summary>True when at least one village of the account is watched.</summary>
    public static bool IsAttackAlertEnable(this AppDbContext context, AccountId accountId)
    {
        return context.Villages
            .Where(x => x.AccountId == accountId.Value)
            .Any(x => x.VillageSetting.Any(s => s.Setting == VillageSettingEnums.AttackAlertEnable && s.Value != 0));
    }

    public static DateTime GetNextAttackCheck(this AppDbContext context, AccountId accountId)
    {
        var seconds = context.ByName(accountId, AccountSettingEnums.AttackCheckMin, AccountSettingEnums.AttackCheckMax, 60);
        // Imported settings are not validated: never reload the page in a tight loop
        return DateTime.Now.AddSeconds(Math.Max(60, seconds));
    }

    /// <summary>True when at least one village sends, receives or balances.</summary>
    public static bool IsTransferResourceEnable(this AppDbContext context, AccountId accountId)
    {
        return context.Villages
            .Where(x => x.AccountId == accountId.Value)
            .Any(x => x.VillageSetting.Any(s => s.Setting == VillageSettingEnums.TransferRole && s.Value != 0));
    }

    public static DateTime GetNextTransfer(this AppDbContext context, AccountId accountId)
    {
        var seconds = context.ByName(accountId, AccountSettingEnums.TransferRepeatMin, AccountSettingEnums.TransferRepeatMax, 60);
        // Imported settings are not validated
        return DateTime.Now.AddSeconds(Math.Max(600, seconds));
    }

    /// <summary>Villages with a role, without their stock.</summary>
    public static List<TransferVillage> GetTransferVillages(this AppDbContext context, AccountId accountId)
    {
        VillageSettingEnums[] names =
        [
            VillageSettingEnums.TransferRole,
            VillageSettingEnums.TransferKeepWarehouse,
            VillageSettingEnums.TransferKeepGranary,
            VillageSettingEnums.TransferFillWarehouse,
            VillageSettingEnums.TransferFillGranary,
        ];

        return context.Villages
            .Where(x => x.AccountId == accountId.Value)
            .Select(x => new { x.Id, x.Name, x.X, x.Y, Settings = x.VillageSetting.Where(s => names.Contains(s.Setting)).ToList() })
            .AsEnumerable()
            .Select(x =>
            {
                var settings = x.Settings.ToDictionary(s => s.Setting, s => s.Value);
                return new TransferVillage(new VillageId(x.Id), x.Name, x.X, x.Y, (TransferRoleEnums)settings.GetValueOrDefault(VillageSettingEnums.TransferRole))
                {
                    KeepWarehouse = settings.GetValueOrDefault(VillageSettingEnums.TransferKeepWarehouse, 100),
                    KeepGranary = settings.GetValueOrDefault(VillageSettingEnums.TransferKeepGranary, 100),
                    FillWarehouse = settings.GetValueOrDefault(VillageSettingEnums.TransferFillWarehouse),
                    FillGranary = settings.GetValueOrDefault(VillageSettingEnums.TransferFillGranary),
                };
            })
            .Where(x => x.Role != TransferRoleEnums.None)
            .ToList();
    }

    public static bool IsCelebrationEnable(this AppDbContext context, VillageId villageId)
    {
        return context.ByName(villageId, VillageSettingEnums.Celebration) != 0;
    }

    public static bool IsSmithyEnable(this AppDbContext context, VillageId villageId)
    {
        return context.BooleanByName(villageId, VillageSettingEnums.SmithyEnable);
    }

    public static Dictionary<TroopEnums, int> GetSmithyTargets(this AppDbContext context, VillageId villageId)
    {
        var tribe = (TribeEnums)context.ByName(villageId, VillageSettingEnums.Tribe);
        return tribe.GetSmithyTroops()
            .Select((troop, index) => (Troop: troop, Level: context.ByName(villageId, VillageSettingEnums.SmithyLevel1 + index)))
            .Where(x => x.Level > 0)
            .ToDictionary(x => x.Troop, x => x.Level);
    }

    public static bool IsDemolishEnable(this AppDbContext context, VillageId villageId)
    {
        return context.ByName(villageId, VillageSettingEnums.DemolishMode) != 0;
    }

    public static bool IsSettleEnable(this AppDbContext context, VillageId villageId)
    {
        return context.BooleanByName(villageId, VillageSettingEnums.SettlerTrain)
            || context.ByName(villageId, VillageSettingEnums.SettleMode) != 0;
    }

    public static bool IsVillageQuestEnable(this AppDbContext context, VillageId villageId)
    {
        return context.BooleanByName(villageId, VillageSettingEnums.AutoClaimQuestEnable);
    }

    public static bool IsNPCEnable(this AppDbContext context, AccountId accountId, VillageId villageId)
    {
        var settingEnable = context.BooleanByName(villageId, VillageSettingEnums.AutoNPCEnable);
        if (!settingEnable) return false;

        var gold = context.AccountsInfo
            .Where(x => x.AccountId == accountId.Value)
            .Select(x => x.Gold)
            .FirstOrDefault();
        if (gold < 3) return false;

        var granaryPercent = (int)context.Storages
           .Where(x => x.VillageId == villageId.Value)
           .Select(x => x.Crop * 100f / x.Granary)
           .FirstOrDefault();

        var autoNPCGranaryPercent = context.ByName(villageId, VillageSettingEnums.AutoNPCGranaryPercent);
        if (granaryPercent < autoNPCGranaryPercent) return false;

        return true;
    }

    public static bool IsRefreshEnable(this AppDbContext context, VillageId villageId)
    {
        return context.BooleanByName(villageId, VillageSettingEnums.AutoRefreshEnable);
    }

    public static bool IsTrainTroopEnable(this AppDbContext context, VillageId villageId)
    {
        return context.BooleanByName(villageId, VillageSettingEnums.TrainTroopEnable);
    }

    private static readonly FrozenSet<BuildingEnums> UnskippableBuildings =
    [
        BuildingEnums.Residence,
        BuildingEnums.Palace,
        BuildingEnums.CommandCenter,
    ];

    public static bool IsInstantUpgradeEnable(this AppDbContext context, AccountId accountId, VillageId villageId)
    {
        var settingEnable = context.BooleanByName(villageId, VillageSettingEnums.CompleteImmediately);
        if (!settingEnable) return false;

        var gold = context.AccountsInfo
            .Where(x => x.AccountId == accountId.Value)
            .Select(x => x.Gold)
            .FirstOrDefault();
        if (gold < 2) return false;

        var queueBuildings = context.QueueBuildings
            .Where(x => x.VillageId == villageId.Value)
            .ToList();

        if (queueBuildings.Count == 0) return false;
        if (queueBuildings.Any(x => UnskippableBuildings.Contains(x.Type))) return false;

        var completeImmediatelyMinimumTime = context.ByName(villageId, VillageSettingEnums.CompleteImmediatelyTime);
        var requiredTime = DateTime.Now.AddMinutes(completeImmediatelyMinimumTime);

        var anyBuilding = queueBuildings
            .Any(x => x.CompleteTime > requiredTime);

        return anyBuilding;
    }
}