namespace MainCore.Shared.Enums
{
    public enum AccountSettingEnums
    {
        ClickDelayMin = 1,
        ClickDelayMax,
        TaskDelayMin,
        TaskDelayMax,
        EnableAutoLoadVillageBuilding,
        UseStartAllButton,
        FarmIntervalMin,
        FarmIntervalMax,
        Tribe,
        WorkTimeMin,
        WorkTimeMax,
        SleepTimeMin,
        SleepTimeMax,
        HeadlessChrome,
        EnableAutoStartAdventure,
        EnableAutoClaimDailyQuest,
        EnableAutoSetHeroPoint,

        // Values are stored in the database: only add new settings at the end
        AttackCheckMin,

        AttackCheckMax,
        AttackAlertSound,

        EnableAutoProductionBonus,

        TransferRepeatMin,
        TransferRepeatMax,
        TransferBalanceThreshold,
        TransferBalanceCrop,
        TransferPreviewOnly,

        PlayAsSitter,

        HelmetSwap,

        FarmAddVillage,
        FarmAddRemaining,
        FarmAddTroop,
        FarmAddAmount,
        FarmAddMaxDistance,
        FarmAddRank,

        FinishVillageFirst,

        FarmAddSource,
        FarmAddMinPopulation,
        FarmAddMaxPopulation,
        FarmMapNoAlliance,
        FarmMapDone,

        FarmSmart,
        FarmMinBounty,
        FarmRestHours,
    }
}