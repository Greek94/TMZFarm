using MainCore.UI.ViewModels.Abstract;
using MainCore.UI.ViewModels.UserControls;

namespace MainCore.UI.Models.Input
{
    public partial class AccountSettingInput : ViewModelBase
    {
        public void Set(Dictionary<AccountSettingEnums, int> settings)
        {
            Tribe.Set((TribeEnums)settings.GetValueOrDefault(AccountSettingEnums.Tribe));
            ClickDelay.Set(settings.GetValueOrDefault(AccountSettingEnums.ClickDelayMin), settings.GetValueOrDefault(AccountSettingEnums.ClickDelayMax));
            TaskDelay.Set(settings.GetValueOrDefault(AccountSettingEnums.TaskDelayMin), settings.GetValueOrDefault(AccountSettingEnums.TaskDelayMax));
            WorkTime.Set(settings.GetValueOrDefault(AccountSettingEnums.WorkTimeMin), settings.GetValueOrDefault(AccountSettingEnums.WorkTimeMax));
            SleepTime.Set(settings.GetValueOrDefault(AccountSettingEnums.SleepTimeMin), settings.GetValueOrDefault(AccountSettingEnums.SleepTimeMax));
            EnableAutoLoadVillage = settings.GetValueOrDefault(AccountSettingEnums.EnableAutoLoadVillageBuilding) == 1;
            HeadlessChrome = settings.GetValueOrDefault(AccountSettingEnums.HeadlessChrome) == 1;
            EnableAutoStartAdventure = settings.GetValueOrDefault(AccountSettingEnums.EnableAutoStartAdventure) == 1;
            EnableAutoClaimDailyQuest = settings.GetValueOrDefault(AccountSettingEnums.EnableAutoClaimDailyQuest) == 1;
            EnableAutoSetHeroPoint = settings.GetValueOrDefault(AccountSettingEnums.EnableAutoSetHeroPoint) == 1;

            // Settings exported by older versions do not have these
            AttackCheckInterval.Set(
                settings.GetValueOrDefault(AccountSettingEnums.AttackCheckMin, AppDbContext.AccountDefaultSettings[AccountSettingEnums.AttackCheckMin]),
                settings.GetValueOrDefault(AccountSettingEnums.AttackCheckMax, AppDbContext.AccountDefaultSettings[AccountSettingEnums.AttackCheckMax]));
            EnableAutoProductionBonus = settings.GetValueOrDefault(AccountSettingEnums.EnableAutoProductionBonus) == 1;
            AttackAlertSound = settings.GetValueOrDefault(AccountSettingEnums.AttackAlertSound, 1) == 1;

            int WithDefault(AccountSettingEnums name) => settings.GetValueOrDefault(name, AppDbContext.AccountDefaultSettings[name]);
            TransferInterval.Set(WithDefault(AccountSettingEnums.TransferRepeatMin), WithDefault(AccountSettingEnums.TransferRepeatMax));
            TransferBalanceThreshold.Set(WithDefault(AccountSettingEnums.TransferBalanceThreshold));
            TransferBalanceCrop = WithDefault(AccountSettingEnums.TransferBalanceCrop) == 1;
            TransferPreviewOnly = WithDefault(AccountSettingEnums.TransferPreviewOnly) == 1;
            HelmetSwap = WithDefault(AccountSettingEnums.HelmetSwap) == 1;
            FinishVillageFirst = WithDefault(AccountSettingEnums.FinishVillageFirst) == 1;

            FarmSmart = WithDefault(AccountSettingEnums.FarmSmart) == 1;
            FarmMinBounty.Set(WithDefault(AccountSettingEnums.FarmMinBounty));
            FarmRestHours.Set(WithDefault(AccountSettingEnums.FarmRestHours));

            FarmInterval.Set(settings.GetValueOrDefault(AccountSettingEnums.FarmIntervalMin), settings.GetValueOrDefault(AccountSettingEnums.FarmIntervalMax));
            UseStartAllButton = settings.GetValueOrDefault(AccountSettingEnums.UseStartAllButton) == 1;
        }

        public Dictionary<AccountSettingEnums, int> Get()
        {
            var tribe = (int)Tribe.Get();
            var (clickDelayMin, clickDelayMax) = ClickDelay.Get();
            var (taskDelayMin, taskDelayMax) = TaskDelay.Get();
            var isAutoLoadVillage = EnableAutoLoadVillage ? 1 : 0;
            var (workTimeMin, workTimeMax) = WorkTime.Get();
            var (sleepTimeMin, sleepTimeMax) = SleepTime.Get();
            var headlessChrome = HeadlessChrome ? 1 : 0;
            var autoStartAdventure = EnableAutoStartAdventure ? 1 : 0;
            var autoClaimDailyQuest = EnableAutoClaimDailyQuest ? 1 : 0;
            var enableAutoSetHeroPoint = EnableAutoSetHeroPoint ? 1 : 0;

            var (attackCheckMin, attackCheckMax) = AttackCheckInterval.Get();
            var attackAlertSound = AttackAlertSound ? 1 : 0;
            var enableAutoProductionBonus = EnableAutoProductionBonus ? 1 : 0;

            var (transferRepeatMin, transferRepeatMax) = TransferInterval.Get();

            var (farmIntervalMin, farmIntervalMax) = FarmInterval.Get();
            var useStartAllButton = UseStartAllButton ? 1 : 0;

            var settings = new Dictionary<AccountSettingEnums, int>()
            {
                { AccountSettingEnums.ClickDelayMin, clickDelayMin },
                { AccountSettingEnums.ClickDelayMax, clickDelayMax },
                { AccountSettingEnums.TaskDelayMin, taskDelayMin },
                { AccountSettingEnums.TaskDelayMax, taskDelayMax },
                { AccountSettingEnums.EnableAutoLoadVillageBuilding, isAutoLoadVillage },

                { AccountSettingEnums.FarmIntervalMin, farmIntervalMin },
                { AccountSettingEnums.FarmIntervalMax, farmIntervalMax },
                { AccountSettingEnums.UseStartAllButton, useStartAllButton },
                { AccountSettingEnums.FarmSmart, FarmSmart ? 1 : 0 },
                { AccountSettingEnums.FarmMinBounty, FarmMinBounty.Get() },
                { AccountSettingEnums.FarmRestHours, FarmRestHours.Get() },

                { AccountSettingEnums.Tribe, tribe },
                { AccountSettingEnums.WorkTimeMax, workTimeMax },
                { AccountSettingEnums.WorkTimeMin, workTimeMin },
                { AccountSettingEnums.SleepTimeMax, sleepTimeMax },
                { AccountSettingEnums.SleepTimeMin, sleepTimeMin },

                { AccountSettingEnums.HeadlessChrome, headlessChrome },
                { AccountSettingEnums.EnableAutoStartAdventure, autoStartAdventure },
                { AccountSettingEnums.EnableAutoClaimDailyQuest, autoClaimDailyQuest },
                { AccountSettingEnums.EnableAutoSetHeroPoint, enableAutoSetHeroPoint },

                { AccountSettingEnums.AttackCheckMin, attackCheckMin },
                { AccountSettingEnums.AttackCheckMax, attackCheckMax },
                { AccountSettingEnums.AttackAlertSound, attackAlertSound },
                { AccountSettingEnums.EnableAutoProductionBonus, enableAutoProductionBonus },

                { AccountSettingEnums.TransferRepeatMin, transferRepeatMin },
                { AccountSettingEnums.TransferRepeatMax, transferRepeatMax },
                { AccountSettingEnums.TransferBalanceThreshold, TransferBalanceThreshold.Get() },
                { AccountSettingEnums.TransferBalanceCrop, TransferBalanceCrop ? 1 : 0 },
                { AccountSettingEnums.TransferPreviewOnly, TransferPreviewOnly ? 1 : 0 },
                { AccountSettingEnums.HelmetSwap, HelmetSwap ? 1 : 0 },
                { AccountSettingEnums.FinishVillageFirst, FinishVillageFirst ? 1 : 0 },
            };
            return settings;
        }

        public TribeSelectorViewModel Tribe { get; } = new();
        public RangeInputViewModel ClickDelay { get; } = new();
        public RangeInputViewModel TaskDelay { get; } = new();

        public RangeInputViewModel WorkTime { get; } = new();
        public RangeInputViewModel SleepTime { get; } = new();
        public RangeInputViewModel FarmInterval { get; } = new();
        public RangeInputViewModel AttackCheckInterval { get; } = new();
        public RangeInputViewModel TransferInterval { get; } = new();
        public AmountInputViewModel TransferBalanceThreshold { get; } = new();
        public AmountInputViewModel FarmMinBounty { get; } = new();
        public AmountInputViewModel FarmRestHours { get; } = new();

        [Reactive]
        private bool _enableAutoLoadVillage;

        [Reactive]
        private bool _headlessChrome;

        [Reactive]
        private bool _enableAutoStartAdventure;

        [Reactive]
        private bool _useStartAllButton;

        [Reactive]
        private bool _enableAutoClaimDailyQuest;

        [Reactive]
        private bool _enableAutoSetHeroPoint;

        [Reactive]
        private bool _attackAlertSound;

        [Reactive]
        private bool _enableAutoProductionBonus;

        [Reactive]
        private bool _transferBalanceCrop;

        [Reactive]
        private bool _transferPreviewOnly;

        [Reactive]
        private bool _helmetSwap;

        [Reactive]
        private bool _finishVillageFirst;

        [Reactive]
        private bool _farmSmart;
    }
}