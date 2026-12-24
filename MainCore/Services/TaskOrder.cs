using MainCore.Features.CheckAttack;
using MainCore.Features.Login;
using MainCore.Features.Sleep;
using MainCore.Features.TrainTroop;
using MainCore.Features.Update;

namespace MainCore.Services;

/// <summary>Chooses the next task of an account.</summary>
public static class TaskOrder
{
    /// <summary>A task of the visited village is done a little early instead of coming back for it.</summary>
    private static readonly TimeSpan Early = TimeSpan.FromMinutes(2);

    /// <returns>Null when nothing has to be done now.</returns>
    public static BaseTask? Next(AccountSchedulerActor actor, DateTime now, bool finishVillageFirst)
    {
        var tasks = actor.Tasks.OrderBy(x => x.ExecuteAt).ToList();
        var due = tasks.Where(x => x.ExecuteAt <= now).ToList();

        if (!finishVillageFirst)
        {
            EndVisit(actor);
            return due.FirstOrDefault();
        }

        if (due.Find(IsUrgent) is { } urgent) return urgent;

        if (actor.VisitedVillage is { } village)
        {
            var next = tasks
                .OfType<VillageTask>()
                .Where(x => x.VillageId == village && !actor.DoneInVisit.Contains(x))
                .FirstOrDefault(x => x.ExecuteAt <= now || (CanBeEarly(x) && x.ExecuteAt <= now + Early));
            if (next is not null)
            {
                actor.DoneInVisit.Add(next);
                return next;
            }
            EndVisit(actor);
        }

        var first = due.FirstOrDefault();
        if (first is VillageTask villageTask)
        {
            actor.VisitedVillage = villageTask.VillageId;
            actor.DoneInVisit.Add(first);
        }
        return first;
    }

    private static void EndVisit(AccountSchedulerActor actor)
    {
        actor.VisitedVillage = null;
        actor.DoneInVisit.Clear();
    }

    private static bool IsUrgent(BaseTask task) => task is LoginTask.Task or SleepTask.Task or CheckAttackTask.Task;

    /// <summary>The others wait for something in the game to finish, so coming early is of no use.</summary>
    private static bool CanBeEarly(BaseTask task) => task is TrainTroopTask.Task or UpdateVillageTask.Task;
}
