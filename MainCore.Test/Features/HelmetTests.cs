using FluentResults;

using MainCore.Features.UseHeroItem;
using MainCore.Infrasturecture.Entities;
using MainCore.Services;
using MainCore.Shared.Enums;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;

namespace MainCore.Test.Features
{
    /// <summary>Runs the helmet change against a small copy of the hero inventory.</summary>
    public sealed class HelmetTests(PlaywrightFixture fixture) : IClassFixture<PlaywrightFixture>, IAsyncLifetime
    {
        private static readonly VillageId HeroVillage = new(32506);

        private readonly IChromeBrowser _browser = Substitute.For<IChromeBrowser>();
        private IHost _host = null!;
        private IPage _page = null!;

        public async ValueTask InitializeAsync()
        {
            _host = AppMixins.GetHostBuilder().Build();
            _page = await fixture.Browser.NewPageAsync();
            _browser.CurrentPage.Returns(_page);
            _browser.AccountId.Returns(new AccountId(1));
            _browser.Click(Arg.Any<ILocator>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.Arg<ILocator>().ClickAsync(new() { Timeout = 5000 });
                return Result.Ok();
            });
        }

        public async ValueTask DisposeAsync()
        {
            await _page.CloseAsync();
            _host.Dispose();
        }

        [Fact]
        public async Task BestHelmetIsWornAndTheOldOneComesBack()
        {
            await Show(11, 10, 13, 14);

            (await Wear(HelmetExtension.Barracks, HeroVillage)).ShouldBe(HeroItemEnums.HelmetCavalry2);
            (await _page.GetHelmets()).Worn.ShouldBe(HeroItemEnums.HelmetInfantry2);

            await Wear([HeroItemEnums.HelmetCavalry2], null);
            (await _page.GetHelmets()).Worn.ShouldBe(HeroItemEnums.HelmetCavalry2);
            (await Clicks()).ShouldBe("14,11");
        }

        [Fact]
        public async Task NothingIsClickedWhenTheBestIsWorn()
        {
            await Show(11, 10, 13);

            (await Wear(HelmetExtension.Stable, HeroVillage)).ShouldBe(HeroItemEnums.None);

            (await Clicks()).ShouldBe("");
        }

        [Fact]
        public async Task NothingIsClickedWithoutAFittingHelmet()
        {
            await Show(11, 10, 13);

            await Wear(HelmetExtension.Experience, null);

            (await Clicks()).ShouldBe("");
        }

        [Fact]
        public async Task NothingIsClickedWhenTheHeroIsElsewhere()
        {
            await Show(11, 13);
            await Wear(HelmetExtension.Barracks, new VillageId(1));

            await Show(11, 13, home: false);
            await Wear(HelmetExtension.Barracks, HeroVillage);

            (await Clicks()).ShouldBe("");
        }

        [Fact]
        public async Task InventoryIsNotReadAgainWhenNothingChanges()
        {
            await Show(11, 10);
            await Wear(HelmetExtension.Barracks, HeroVillage);

            var tracker = _host.Services.GetRequiredService<HelmetTracker>();

            tracker.IsNothingToDo(new(1), HelmetExtension.Barracks).ShouldBeTrue();
            tracker.IsNothingToDo(new(1), HelmetExtension.Stable).ShouldBeTrue();
            tracker.IsNothingToDo(new(2), HelmetExtension.Stable).ShouldBeFalse();
        }

        [Theory]
        [InlineData(BuildingEnums.GreatBarracks, 13)]
        [InlineData(BuildingEnums.Stable, 10)]
        public void HelmetFitsTheBuilding(BuildingEnums building, int first)
        {
            ((int)building.GetHelmets()[0]).ShouldBe(first);
            BuildingEnums.Workshop.GetHelmets().ShouldBeEmpty();
        }

        private async Task<HeroItemEnums> Wear(HeroItemEnums[] helmets, VillageId? villageId)
        {
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<WearHelmetCommand.Handler>()
                .HandleAsync(new(_browser, helmets, villageId), TestContext.Current.CancellationToken);
        }

        private Task<string> Clicks() => _page.EvaluateAsync<string>("() => window.clicks.join()");

        private Task Show(int worn, params int[] bag) => Show(worn, bag, true);

        private Task Show(int worn, int bag, bool home) => Show(worn, [bag], home);

        private async Task Show(int worn, int[] bag, bool home)
        {
            static string Item(int type, string click) => $"<div class='heroItem helmet' data-slot='helmet' {click}><div class='item item{type} neutral'>{type}</div></div>";
            await _page.SetContentAsync($$"""
                <script>
                window.clicks = [];
                function wear(e) {
                    const old = document.querySelector('.equipmentSlots .item'), next = e.querySelector('.item');
                    clicks.push(next.textContent);
                    setTimeout(() => { e.append(old); document.querySelector('.equipmentSlots .heroItem').append(next); }, 200);
                }
                </script>
                <div class="heroStatus"><a href="/building?newdid=32506&amp;id=16&amp;&amp;tt=2"><i class="{{(home ? "heroHome" : "heroRunning")}}"></i></a></div>
                <div id="heroV2"><div class="inventoryPageWrapper ">
                  <div class="equipmentSlots">{{Item(worn, "")}}</div>
                  <div class="heroItems">{{string.Concat(bag.Select(x => Item(x, "onclick='wear(this)'")))}}<div class="heroItem empty" data-slot="inventory"><div class="item"></div></div></div>
                </div></div>
                """);
        }
    }
}
