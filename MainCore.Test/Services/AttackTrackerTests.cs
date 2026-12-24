using MainCore.Infrasturecture.Entities;
using MainCore.Services;

namespace MainCore.Test.Services
{
    public class AttackTrackerTests
    {
        private static readonly AccountId Account = new(1);
        private static readonly VillageId Village = new(10);

        [Fact]
        public void EachAttackIsReportedOnce()
        {
            var tracker = new AttackTracker();

            tracker.Update(Account, Village, 0).ShouldBe(0);
            tracker.Update(Account, Village, 1).ShouldBe(1);
            tracker.Update(Account, Village, 1).ShouldBe(0); // same attack
            tracker.Update(Account, Village, 3).ShouldBe(2); // two more
            tracker.Update(Account, Village, 2).ShouldBe(0); // one landed
            tracker.Update(Account, Village, 0).ShouldBe(0);
            tracker.Update(Account, Village, 1).ShouldBe(1); // a later attack
        }

        [Fact]
        public void VillagesAndAccountsAreSeparate()
        {
            var tracker = new AttackTracker();

            tracker.Update(Account, Village, 1).ShouldBe(1);
            tracker.Update(Account, new VillageId(11), 1).ShouldBe(1);
            tracker.Update(new AccountId(2), Village, 1).ShouldBe(1);
        }

        [Fact]
        public void ForgottenVillageIsReportedAgain()
        {
            var tracker = new AttackTracker();

            tracker.Update(Account, Village, 1);
            tracker.Forget(Account, Village);

            tracker.Update(Account, Village, 1).ShouldBe(1);
        }
    }
}
