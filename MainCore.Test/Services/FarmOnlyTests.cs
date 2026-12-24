using MainCore.Infrasturecture;
using MainCore.Shared.Enums;

namespace MainCore.Test.Services
{
    /// <summary>This program only adds farms: nothing else may start by itself for a new account.</summary>
    public class FarmOnlyTests
    {
        [Fact]
        public void NewAccountStartsNothingElse()
        {
            AccountSettingEnums[] account =
            [
                AccountSettingEnums.EnableAutoLoadVillageBuilding, AccountSettingEnums.EnableAutoStartAdventure, AccountSettingEnums.EnableAutoClaimDailyQuest,
                AccountSettingEnums.EnableAutoSetHeroPoint, AccountSettingEnums.EnableAutoProductionBonus, AccountSettingEnums.FarmAddRemaining,
            ];
            account.ShouldAllBe(x => AppDbContext.AccountDefaultSettings[x] == 0);
            AppDbContext.VillageDefaultSettings[VillageSettingEnums.AttackAlertEnable].ShouldBe(0);
        }
    }
}
