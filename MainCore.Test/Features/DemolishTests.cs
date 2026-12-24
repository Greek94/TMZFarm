using FluentResults;

using MainCore.Features.Demolish;
using MainCore.Infrasturecture.Entities;
using MainCore.Services;
using MainCore.Shared.Enums;
using MainCore.UI.ViewModels.UserControls;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;

namespace MainCore.Test.Features
{
    /// <summary>Runs the real selectors against a small copy of the Main Building.</summary>
    public sealed class DemolishTests(PlaywrightFixture fixture) : IClassFixture<PlaywrightFixture>, IAsyncLifetime
    {
        private readonly IChromeBrowser _browser = Substitute.For<IChromeBrowser>();
        private IHost _host = null!;
        private IPage _page = null!;

        public async ValueTask InitializeAsync()
        {
            _host = AppMixins.GetHostBuilder().Build();
            _page = await fixture.Browser.NewPageAsync();
            _browser.CurrentPage.Returns(_page);
            _browser.Click(Arg.Any<ILocator>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.Arg<ILocator>().ClickAsync(new() { Timeout = 5000 });
                return Result.Ok();
            });
            await _page.SetContentAsync("""
                <script>window.pressed = [];</script>
                <div id="servertime"><span class="timer">1</span></div>
                <form class="demolish_building" onsubmit="pressed.push('green' + demolish.value); this.remove(); return false;">
                  <select id="demolish" name="abriss">
                    <option value="20">20 Warehouse 16</option>
                    <option value="26">26 Main Building 10</option>
                    <option value="39">39 Rally Point 1</option>
                  </select>
                  <button type="submit" id="btn_demolish" class="textButtonV1 green ">Demolish</button>
                  <div class="demolishNow"><button type="button" class="textButtonV1 gold " onclick="pressed.push('gold')">Demolish completely 5</button></div>
                </form>
                """);
        }

        public async ValueTask DisposeAsync()
        {
            await _page.CloseAsync();
            _host.Dispose();
        }

        [Theory]
        [InlineData(20, 16)]
        [InlineData(26, 10)]
        [InlineData(39, 1)]
        [InlineData(21, null)]
        public async Task LevelIsReadFromTheForm(int location, int? level)
        {
            (await _page.GetDemolishLevel(location)).ShouldBe(level);
        }

        [Fact]
        public async Task ChosenSlotIsPressedOnceWithoutGold()
        {
            (await Demolish(26, 10)).ShouldBeTrue();

            (await Pressed()).ShouldBe("green26");
        }

        [Fact]
        public async Task NothingIsPressedWhenTheLevelIsDifferent()
        {
            (await Demolish(20, 15)).ShouldBeFalse();

            (await Pressed()).ShouldBe("");
        }

        [Fact]
        public void OnlyDemolishableBuildingsAreListed()
        {
            var input = new DemolishInputViewModel();
            input.Set(1, 20, BuildingEnums.Warehouse, 5);
            input.SetBuildings([
                Slot(1, BuildingEnums.Woodcutter, 10),
                Slot(20, BuildingEnums.Warehouse, 16),
                Slot(21, BuildingEnums.Site, -1),
                Slot(40, BuildingEnums.CityWall, 5)]);

            input.Buildings.Select(x => x.Content.Location).ShouldBe([0, 20]);
            input.GetBuilding().ShouldBe((20, BuildingEnums.Warehouse));
        }

        [Fact]
        public void AnotherBuildingInTheSlotIsNotChosen()
        {
            var input = new DemolishInputViewModel();
            input.Set(2, 20, BuildingEnums.Warehouse, 0);
            input.SetBuildings([Slot(20, BuildingEnums.Granary, 3)]);

            input.GetBuilding().Location.ShouldBe(0);
        }

        private async Task<bool> Demolish(int location, int level)
        {
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<DemolishCommand.Handler>()
                .HandleAsync(new(_browser, location, level), TestContext.Current.CancellationToken);
        }

        private Task<string> Pressed() => _page.EvaluateAsync<string>("() => window.pressed.join()");

        private static Building Slot(int location, BuildingEnums type, int level) => new() { Location = location, Type = type, Level = level };
    }
}
