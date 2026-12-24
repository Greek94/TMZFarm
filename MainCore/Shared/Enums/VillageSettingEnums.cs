namespace MainCore.Shared.Enums
{
    public enum VillageSettingEnums
    {
        // Building
        UseHeroResourceForBuilding = 1,

        ApplyRomanQueueLogicWhenBuilding,
        UseSpecialUpgrade,

        // Complete now
        CompleteImmediately,

        // General
        Tribe,

        // Train troop
        TrainTroopEnable,

        TrainTroopRepeatTimeMin,
        TrainTroopRepeatTimeMax,
        TrainWhenLowResource,

        BarrackTroop,
        BarrackAmountMin,
        BarrackAmountMax,

        StableTroop,
        StableAmountMin,
        StableAmountMax,

        GreatBarrackTroop,
        GreatBarrackAmountMin,
        GreatBarrackAmountMax,

        GreatStableTroop,
        GreatStableAmountMin,
        GreatStableAmountMax,

        WorkshopTroop,
        WorkshopAmountMin,
        WorkshopAmountMax,

        // NPC
        AutoNPCEnable,

        AutoNPCOverflow,
        AutoNPCGranaryPercent,
        AutoNPCWood,
        AutoNPCClay,
        AutoNPCIron,
        AutoNPCCrop,

        // Refresh
        AutoRefreshEnable,

        AutoRefreshMin,
        AutoRefreshMax,

        // Claim quest
        AutoClaimQuestEnable,

        CompleteImmediatelyTime,

        // Values are stored in the database: only add new settings at the end
        AttackAlertEnable,

        // Send resources
        TransferRole,

        TransferKeepWarehouse,
        TransferKeepGranary,
        TransferFillWarehouse,
        TransferFillGranary,

        // Town Hall and Smithy
        Celebration,

        SmithyEnable,

        /// <summary>Target level of the first troop of the tribe, 0 is off. The next seven troops follow in order.</summary>
        SmithyLevel1,
        SmithyLevel2,
        SmithyLevel3,
        SmithyLevel4,
        SmithyLevel5,
        SmithyLevel6,
        SmithyLevel7,
        SmithyLevel8,

        // Settlers
        SettlerTrain,

        SettleMode,
        SettleX,
        SettleY,
        SettleValley,
        SettleDistance,

        // Main Building
        DemolishMode,

        /// <summary>Slot of the building, 0 is not set.</summary>
        DemolishLocation,

        /// <summary>What stood in the slot when it was chosen: anything else is never demolished.</summary>
        DemolishType,
        DemolishLevel,
    }
}