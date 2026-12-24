using MainCore.Features.CheckAttack;
using MainCore.Features.Research;
using MainCore.Features.StartAdventure;
using MainCore.Features.TrainTroop;
using MainCore.Infrasturecture.Entities;
using MainCore.Services;
using MainCore.Shared.Tasks;
using MainCore.Infrasturecture;

using Microsoft.EntityFrameworkCore;

namespace MainCore.Test.Services
{
    public sealed class TaskOrderTests
    {
        private static readonly DateTime Now = new(2026, 12, 24, 12, 0, 0);
        private static readonly AccountId Account = new(1);
        private static readonly VillageId A = new(10);
        private static readonly VillageId B = new(20);

        private readonly AccountSchedulerActor _actor = new(Account, new RxQueue(Substitute.For<IDbContextFactory<AppDbContext>>()));

        private T Add<T>(T task, double minutes) where T : BaseTask
        {
            task.ExecuteAt = Now.AddMinutes(minutes);
            _actor.Tasks.Add(task);
            return task;
        }

        /// <summary>Runs the chosen task and moves it an hour ahead.</summary>
        private BaseTask? Run(bool villageFirst = true, double repeat = 60)
        {
            var task = TaskOrder.Next(_actor, Now, villageFirst);
            task?.ExecuteAt = Now.AddMinutes(repeat);
            return task;
        }

        [Fact]
        public void TasksOfOneVillageAreDoneBeforeTheNext()
        {
            var a1 = Add(new TrainTroopTask.Task(Account, A), -9);
            var b1 = Add(new TrainTroopTask.Task(Account, B), -8);
            var a2 = Add(new SmithyTask.Task(Account, A), -7);
            var b2 = Add(new SmithyTask.Task(Account, B), -6);

            new[] { Run(), Run(), Run(), Run(), Run() }.ShouldBe([a1, a2, b1, b2, null]);
        }

        [Fact]
        public void OnlyTheTimeCountsWhenItIsOff()
        {
            var a1 = Add(new TrainTroopTask.Task(Account, A), -9);
            var b1 = Add(new TrainTroopTask.Task(Account, B), -8);
            var a2 = Add(new SmithyTask.Task(Account, A), -7);

            new[] { Run(false), Run(false), Run(false), Run(false) }.ShouldBe([a1, b1, a2, null]);
        }

        [Fact]
        public void AttackCheckGoesFirstAndOtherAccountTasksWait()
        {
            var a1 = Add(new TrainTroopTask.Task(Account, A), -9);
            var adventure = Add(new StartAdventureTask.Task(Account), -8);
            var a2 = Add(new SmithyTask.Task(Account, A), -7);
            Run().ShouldBe(a1);
            var attack = Add(new CheckAttackTask.Task(Account), -1);

            new[] { Run(), Run(), Run() }.ShouldBe([attack, a2, adventure]);
        }

        [Fact]
        public void TrainingIsDoneALittleEarlyButGameTimersAreNot()
        {
            var a1 = Add(new CelebrationTask.Task(Account, A), -1);
            var early = Add(new TrainTroopTask.Task(Account, A), 1.5);
            Add(new SmithyTask.Task(Account, A), 1.5);

            new[] { Run(), Run(), Run() }.ShouldBe([a1, early, null]);
        }

        [Fact]
        public void TaskThatRepeatsQuicklyDoesNotHoldTheBot()
        {
            var a1 = Add(new TrainTroopTask.Task(Account, A), -9);
            var b1 = Add(new TrainTroopTask.Task(Account, B), -8);

            Run(repeat: 0).ShouldBe(a1);
            Run().ShouldBe(b1);
            Run().ShouldBe(a1);
        }

        [Fact]
        public void NothingIsDoneTooEarly()
        {
            Add(new TrainTroopTask.Task(Account, A), 1);

            Run().ShouldBeNull();
        }
    }
}
