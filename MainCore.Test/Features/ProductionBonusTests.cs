using FluentResults;

using MainCore.Features.ProductionBonus;
using MainCore.Services;
using MainCore.Shared.Enums;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;

namespace MainCore.Test.Features
{
    /// <summary>Runs the real selectors and video steps against a small copy of the Advantages dialog.</summary>
    public sealed class ProductionBonusTests(PlaywrightFixture fixture) : IClassFixture<PlaywrightFixture>, IAsyncLifetime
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
        }

        public async ValueTask DisposeAsync()
        {
            await _page.CloseAsync();
            _host.Dispose();
        }

        [Fact]
        public async Task OnlyResourcesWithoutAnyBonusAreMissing()
        {
            await _page.SetContentAsync(Bar(1, "videoFeature") + Bar(2, "") + Bar(3, "premiumFeature") + Bar(4, ""));

            (await _page.GetMissingProductionBonuses()).ShouldBe([ProductionBonusEnums.Clay, ProductionBonusEnums.Crop]);
        }

        [Fact]
        public async Task UnknownPageHasNothingMissing()
        {
            await _page.SetContentAsync("<p>Login</p>");

            (await _page.GetMissingProductionBonuses()).ShouldBeEmpty();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task VideoIsWatchedWithoutTouchingGold(bool infoScreen)
        {
            await ShowDialog(infoScreen);

            var result = await Watch(ProductionBonusEnums.Clay);

            result.IsSuccess.ShouldBeTrue();
            (await _page.EvaluateAsync<string>("() => window.pressed.join()")).ShouldBe(infoScreen ? "clay,watch" : "clay");
        }

        [Theory]
        [InlineData(ProductionBonusEnums.Lumber)]
        [InlineData(ProductionBonusEnums.Iron)]
        public async Task NothingIsPressedWithoutAFreeButton(ProductionBonusEnums resource)
        {
            await ShowDialog(false);

            var result = await Watch(resource);

            result.IsFailed.ShouldBeTrue();
            (await _page.EvaluateAsync<string>("() => window.pressed.join()")).ShouldBe("");
        }

        [Fact]
        public async Task ShopIsSwitchedFromBuyGoldToAdvantages()
        {
            _browser.Wait(Arg.Any<ILocator>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.Arg<ILocator>().WaitForAsync(new() { Timeout = 5000 });
                return Result.Ok();
            });
            await _page.SetContentAsync("""
                <script>
                function shop() { document.body.insertAdjacentHTML('beforeend', '<div class="dialog paymentShopV5"><a class="tabItem active">Buy Gold</a><a class="tabItem">Vouchers</a><a class="tabItem" onclick="advantages()">Advantages</a><div id="content">36</div></div>'); }
                function advantages() { document.getElementById('content').innerHTML = '<div class="advantagesBonusBox cropProductionBonus">Crop</div>'; }
                </script>
                <a class="shop" onclick="shop()"><svg class="goldCoin" width="50" height="50"><rect width="50" height="50" /></svg></a>
                """);

            using var scope = _host.Services.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<OpenAdvantagesCommand.Handler>()
                .HandleAsync(new(_browser, ProductionBonusEnums.Crop), TestContext.Current.CancellationToken);

            result.IsSuccess.ShouldBeTrue();
        }

        private async Task<Result> Watch(ProductionBonusEnums resource)
        {
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<WatchBonusVideoCommand.Handler>()
                .HandleAsync(new(_browser, resource), TestContext.Current.CancellationToken);
        }

        private static string Bar(int index, string type) =>
            $"<a class=\"stockBarButton resource{index}\"><svg class=\"{type} advantageBonusArrow productionBoost\"></svg></a>";

        /// <summary>Lumber is active, clay has a free button, iron can only be bought.</summary>
        private Task ShowDialog(bool infoScreen) => _page.SetContentAsync($$"""
            <script>
            window.pressed = [];
            function play() { document.getElementById('videoFeature').className = ''; setTimeout(() => document.getElementById('videoFeature').remove(), 5000); }
            function video() {
                pressed.push('clay');
                document.body.insertAdjacentHTML('beforeend', '<div id="videoFeature"></div>');
                if (!{{(infoScreen ? "true" : "false")}}) return play();
                videoFeature.className = 'infoScreen';
                videoFeature.innerHTML = '<button class="purple" onclick="pressed.push(\'watch\');play()">Watch video</button>';
            }
            </script>
            <div class="dialog paymentShopV5">
              <div class="advantagesBonusBox lumberProductionBonus active"><button class="gold" onclick="pressed.push('gold')">Upgrade 5</button><button class="purple" onclick="pressed.push('active')">Activate</button></div>
              <div class="advantagesBonusBox clayProductionBonus"><button class="gold" onclick="pressed.push('gold')">Activate 5</button><button class="purple" onclick="video()">Activate</button></div>
              <div class="advantagesBonusBox ironProductionBonus"><button class="gold" onclick="pressed.push('gold')">Activate 5</button></div>
            </div>
            """);
    }
}
