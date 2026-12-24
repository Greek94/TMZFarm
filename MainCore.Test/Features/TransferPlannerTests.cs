using MainCore.Features.TransferResource;
using MainCore.Infrasturecture.Entities;
using MainCore.Services;
using MainCore.Shared.Enums;

namespace MainCore.Test.Features
{
    public class TransferPlannerTests
    {
        private static TransferVillage Village(int id, long wood, long clay, long iron, long crop, long storage = 100_000) =>
            new(new VillageId(id), $"V{id}", id, id, TransferRoleEnums.None)
            {
                Stock = new(wood, clay, iron, crop),
                Warehouse = storage,
                Granary = storage,
                KeepWarehouse = 70,
                KeepGranary = 100,
                FillWarehouse = 90,
                FillGranary = 80,
            };

        [Fact]
        public void SupplierSendsOnlyItsSurplusToTheEmptiestReceiver()
        {
            var shipment = TransferPlanner.Supply(Village(1, 90_000, 70_000, 75_050, 99_000), [Village(2, 50_000, 50_000, 50_000, 0), Village(3, 0, 0, 0, 0)], long.MaxValue);

            shipment.ShouldNotBeNull();
            shipment.To.Id.ShouldBe(new VillageId(3));
            shipment.Amount.ShouldBe(new ResourceAmount(20_000, 0, 5_000, 0));
        }

        [Fact]
        public void ReceiverIsNotFilledAboveItsLimitCountingIncoming()
        {
            var receiver = Village(2, 60_000, 95_000, 0, 0) with { Incoming = new(25_000, 0, 0, 0) };

            var shipment = TransferPlanner.Supply(Village(1, 100_000, 100_000, 0, 0), [receiver], long.MaxValue);

            shipment.ShouldNotBeNull();
            shipment.Amount.ShouldBe(new ResourceAmount(5_000, 0, 0, 0));
        }

        [Fact]
        public void FullReceiverIsSkippedForTheNextOne()
        {
            var full = Village(2, 90_000, 90_000, 90_000, 0);
            var other = Village(3, 85_000, 90_000, 90_000, 90_000);

            TransferPlanner.Supply(Village(1, 100_000, 0, 0, 0), [full, other], long.MaxValue)!.To.Id.ShouldBe(new VillageId(3));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(400)]
        public void NothingIsSentWithoutEnoughMerchants(long carry)
        {
            TransferPlanner.Supply(Village(1, 100_000, 0, 0, 0), [Village(2, 0, 0, 0, 0)], carry).ShouldBeNull();
        }

        [Fact]
        public void ShipmentIsShrunkToWhatMerchantsCarry()
        {
            var amount = TransferPlanner.Fit(new(30_000, 20_000, 10_000, 0), 6_000);

            amount.ShouldBe(new ResourceAmount(3_000, 2_000, 1_000, 0));
        }

        [Fact]
        public void BalanceMovesBothSidesToTheAverage()
        {
            var shipment = TransferPlanner.Balance([Village(1, 80_000, 0, 0, 0), Village(2, 20_000, 0, 0, 0)], 20, true).ShouldHaveSingleItem();

            shipment.From.Id.ShouldBe(new VillageId(1));
            shipment.Amount.ShouldBe(new ResourceAmount(30_000, 0, 0, 0));
        }

        [Fact]
        public void BalanceComparesPercentNotAmount()
        {
            // 50% and 50%
            TransferPlanner.Balance([Village(1, 50_000, 0, 0, 0), Village(2, 5_000, 0, 0, 0, storage: 10_000)], 20, true).ShouldBeEmpty();
        }

        [Fact]
        public void BalanceRespectsThresholdAndCropSetting()
        {
            TransferVillage[] group = [Village(1, 55_000, 0, 0, 90_000), Village(2, 45_000, 0, 0, 10_000)];

            TransferPlanner.Balance(group, 20, false).ShouldBeEmpty();
            TransferPlanner.Balance(group, 20, true).ShouldHaveSingleItem().Amount.ShouldBe(new ResourceAmount(0, 0, 0, 40_000));
        }

        [Fact]
        public void BalanceNeverSendsWhatIsStillOnTheWay()
        {
            var from = Village(1, 1_000, 0, 0, 0) with { Incoming = new(90_000, 0, 0, 0) };

            TransferPlanner.Balance([from, Village(2, 0, 0, 0, 0)], 20, true).ShouldHaveSingleItem().Amount.Wood.ShouldBe(1_000);
        }

        [Fact]
        public void BalanceDoesNotOverfillATakerWithManyGivers()
        {
            var taker = Village(9, 0, 0, 0, 0);
            var shipments = TransferPlanner.Balance([Village(1, 90_000, 0, 0, 0), Village(2, 90_000, 0, 0, 0), Village(3, 90_000, 0, 0, 0), taker], 20, true);

            shipments.Sum(x => x.Amount.Wood).ShouldBeLessThanOrEqualTo(67_500);
            shipments.ShouldAllBe(x => x.To.Id == taker.Id);
        }

        [Fact]
        public void TrackerForgetsArrivedShipments()
        {
            var tracker = new TransferTracker();
            var village = new VillageId(1);
            tracker.Add(village, DateTime.Now.AddMinutes(-1), new(1, 1, 1, 1));
            tracker.Add(village, DateTime.Now.AddMinutes(5), new(100, 0, 0, 0));
            tracker.Add(village, DateTime.Now.AddMinutes(9), new(200, 0, 0, 5));

            tracker.GetIncoming(village).ShouldBe(new ResourceAmount(300, 0, 0, 5));
            tracker.GetIncoming(new VillageId(2)).ShouldBe(default);
        }
    }
}
