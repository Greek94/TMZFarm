using MainCore.Features.ClaimVillageQuest;
using MainCore.Features.Demolish;
using MainCore.Features.InstantUpgrade;
using MainCore.Features.NPC;
using MainCore.Features.Research;
using MainCore.Features.Settle;
using MainCore.Features.TrainTroop;
using MainCore.Features.TransferResource;
using MainCore.Features.Update;

namespace MainCore.UI.ViewModels.Tabs.Villages
{
    public static class VillageSettingViewModelExtension
    {
        public static void TriggerTask(this AppDbContext context, TaskManager taskManager, AccountId accountId, VillageId villageId, Dictionary<VillageSettingEnums, int> settings)
        {
            if (settings.ContainsKey(VillageSettingEnums.CompleteImmediately))
            {
                if (settings[VillageSettingEnums.CompleteImmediately] == 1)
                {
                    if (context.IsInstantUpgradeEnable(accountId, villageId))
                    {
                        taskManager.Add(new InstantUpgradeTask.Task(accountId, villageId));
                    }
                }
                else
                {
                    taskManager.Remove<InstantUpgradeTask.Task>(accountId, villageId);
                }
            }

            if (settings.ContainsKey(VillageSettingEnums.TrainTroopEnable))
            {
                if (settings[VillageSettingEnums.TrainTroopEnable] == 1)
                {
                    if (context.IsTrainTroopEnable(villageId))
                    {
                        taskManager.Add(new TrainTroopTask.Task(accountId, villageId));
                    }
                }
                else
                {
                    taskManager.Remove<TrainTroopTask.Task>(accountId, villageId);
                }
            }

            if (settings.ContainsKey(VillageSettingEnums.AutoNPCEnable))
            {
                if (settings[VillageSettingEnums.AutoNPCEnable] == 1)
                {
                    if (context.IsNPCEnable(accountId, villageId))
                    {
                        taskManager.Add(new NPCTask.Task(accountId, villageId));
                    }
                }
                else
                {
                    taskManager.Remove<NPCTask.Task>(accountId, villageId);
                }
            }

            if (settings.ContainsKey(VillageSettingEnums.Celebration))
            {
                if (context.IsCelebrationEnable(villageId))
                {
                    taskManager.Add(new CelebrationTask.Task(accountId, villageId));
                }
                else
                {
                    taskManager.Remove<CelebrationTask.Task>(accountId, villageId);
                }
            }

            if (settings.ContainsKey(VillageSettingEnums.SmithyEnable))
            {
                if (context.IsSmithyEnable(villageId))
                {
                    taskManager.Add(new SmithyTask.Task(accountId, villageId));
                }
                else
                {
                    taskManager.Remove<SmithyTask.Task>(accountId, villageId);
                }
            }

            if (settings.ContainsKey(VillageSettingEnums.SettleMode))
            {
                if (context.IsSettleEnable(villageId))
                {
                    taskManager.Add(new SettleTask.Task(accountId, villageId));
                }
                else
                {
                    taskManager.Remove<SettleTask.Task>(accountId, villageId);
                }
            }

            if (settings.ContainsKey(VillageSettingEnums.DemolishMode))
            {
                if (context.IsDemolishEnable(villageId))
                {
                    taskManager.Add(new DemolishTask.Task(accountId, villageId));
                }
                else
                {
                    taskManager.Remove<DemolishTask.Task>(accountId, villageId);
                }
            }

            if (settings.ContainsKey(VillageSettingEnums.TransferRole))
            {
                if (context.IsTransferResourceEnable(accountId))
                {
                    // Leaves a moment to set the other villages first
                    taskManager.Add(new TransferResourceTask.Task(accountId) { ExecuteAt = DateTime.Now.AddMinutes(1) });
                }
                else
                {
                    taskManager.Remove<TransferResourceTask.Task>(accountId);
                }
            }

            if (settings.ContainsKey(VillageSettingEnums.AutoRefreshEnable))
            {
                if (settings[VillageSettingEnums.AutoRefreshEnable] == 1)
                {
                    if (context.IsRefreshEnable(villageId))
                    {
                        taskManager.Add(new UpdateVillageTask.Task(accountId, villageId));
                    }
                }
                else
                {
                    taskManager.Remove<UpdateVillageTask.Task>(accountId, villageId);
                }
            }

            if (settings.ContainsKey(VillageSettingEnums.AutoClaimQuestEnable))
            {
                if (settings[VillageSettingEnums.AutoClaimQuestEnable] == 1)
                {
                    if (context.IsVillageQuestEnable(villageId))
                    {
                        taskManager.Add(new ClaimVillageQuestTask.Task(accountId, villageId));
                    }
                }
                else
                {
                    taskManager.Remove<ClaimVillageQuestTask.Task>(accountId, villageId);
                }
            }
        }
    }
}