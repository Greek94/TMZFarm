using FluentResults;

using MainCore.Features.Research;
using MainCore.Services;
using MainCore.Shared.Enums;
using MainCore.UI.ViewModels.UserControls;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;

namespace MainCore.Test.Features
{
    /// <summary>Runs the real selectors against small copies of the Town Hall and Smithy pages.</summary>
    public sealed class ResearchTests(PlaywrightFixture fixture) : IClassFixture<PlaywrightFixture>, IAsyncLifetime
    {
        private const string Gold = """<button class="textButtonV1 gold exchange" onclick="press('gold')">Exchange resources</button>""";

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
        public async Task OnlyAffordableCelebrationHasAButton()
        {
            await Show(Celebration(Hold(1)) + Celebration(Gold));

            (await _page.GetCelebrationButton(CelebrationEnums.Small).CountAsync()).ShouldBe(1);
            (await _page.GetCelebrationButton(CelebrationEnums.Great).CountAsync()).ShouldBe(0);
        }

        [Fact]
        public async Task CelebrationIsStartedOnce()
        {
            await Show(Celebration(Hold(1)) + Celebration(Hold(2)));

            (await Start(_page.GetCelebrationButton(CelebrationEnums.Great))).ShouldBeTrue();

            (await Pressed()).ShouldBe("do2");
            (await _page.GetRunningResearches()).ShouldBe([TimeSpan.FromSeconds(1200)]);
        }

        [Fact]
        public async Task LevelIncludesRunningUpgrade()
        {
            await Show(Unit(52, "Level &#x202d;10&#x202c; + 1", "") + Unit(55, "Level 5", ""));

            (await _page.GetImproveLevel(TroopEnums.AshWarden)).ShouldBe(11);
            (await _page.GetImproveLevel(TroopEnums.AnhurGuard)).ShouldBe(5);
            (await _page.GetImproveLevel(TroopEnums.SlaveMilitia)).ShouldBeNull();
        }

        [Fact]
        public async Task LowestAffordableTroopBelowItsTargetIsImproved()
        {
            // 51 has reached its target, 52 is too expensive now, 55 is higher than 56
            await Show(Unit(51, "Level 0", Improve(51)) + Unit(52, "Level 1", Gold) + Unit(55, "Level 5", Improve(55)) + Unit(56, "Level 3", Improve(56)));
            var targets = new Dictionary<TroopEnums, int>
            {
                [TroopEnums.SlaveMilitia] = 0,
                [TroopEnums.AshWarden] = 10,
                [TroopEnums.AnhurGuard] = 10,
                [TroopEnums.ReshephChariot] = 10,
            };

            var next = await SmithyTask.Choose(_page, targets, await SmithyTask.GetLevels(_page, targets));

            next.ShouldBe((TroopEnums.ReshephChariot, 3));
            (await Start(_page.GetImproveButton(next!.Value.Troop))).ShouldBeTrue();
            (await Pressed()).ShouldBe("u56");
        }

        [Fact]
        public async Task NothingRunningAfterThePressIsNotConfirmed()
        {
            await Show("""<div class="research"><div class="cta"><button class="green" onclick="sent.push('x')">Hold</button></div></div>""");

            (await Start(_page.Locator("div.research button.green"))).ShouldBeFalse();
            (await Pressed()).ShouldBe("x");
        }

        [Fact]
        public void SmithyTroopsFollowTheTribe()
        {
            TribeEnums.Egyptians.GetSmithyTroops().ShouldBe([.. Enumerable.Range(51, 8).Select(x => (TroopEnums)x)]);
            TribeEnums.Gauls.GetSmithyTroops()[0].ShouldBe(TroopEnums.Phalanx);
            TribeEnums.Any.GetSmithyTroops().ShouldBeEmpty();
        }

        [Fact]
        public void LevelsAreKeptWhileTheTribeIsUnknown()
        {
            int[] levels = [0, 5, 0, 0, 20, 0, 0, 1];
            var input = new SmithyInputViewModel();

            input.Set(levels, TribeEnums.Any);
            input.Get().ShouldBe(levels);

            input.ChangeTribe(TribeEnums.Egyptians);
            input.Get().ShouldBe(levels);
        }

        private async Task<bool> Start(ILocator button)
        {
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<StartResearchCommand.Handler>()
                .HandleAsync(new(_browser, button, "test"), TestContext.Current.CancellationToken);
        }

        private Task<string> Pressed() => _page.EvaluateAsync<string>("() => window.sent.join('|')");

        private static string Hold(int id)
            => $"""<button class="textButtonV1 green " onclick="press('do{id}'); '/building?id=24&amp;action=celebration&amp;do={id}&amp;t=1'; return false;">Hold</button>""";

        private static string Improve(int unit)
            => $"""<button class="textButtonV1 green contracting" onclick="press('u{unit}')">Improve</button></div><div class="cta"><button class="textButtonV1 purple contracting" onclick="press('video')">Improve faster</button>""";

        private static string Celebration(string button)
            => $"""<div class="research"><div class="information"><div class="title">Celebration</div><div class="cta">{button}</div></div></div>""";

        private static string Unit(int id, string level, string button)
            => $"""<div class="research"><div class="information"><div class="title"><img class="unit u{id}"><span class="level"> {level} </span><span class="furtherInfo">(present 911)</span></div><div class="cta">{button}</div></div></div>""";

        /// <summary>The upgrade button of the building itself is green too and must never be pressed.</summary>
        private Task Show(string researches) => _page.SetContentAsync($$"""
            <script>
            window.sent = [];
            function press(what) { sent.push(what); setTimeout(() => running.innerHTML = '<table class="under_progress"><tbody><tr><td class="dur"><span class="timer" value="1200">0:20:00</span></td></tr></tbody></table>', 500); }
            </script>
            <button class="textButtonV1 green build" onclick="press('building')">Upgrade to level 11</button>
            <div class="researches">{{researches}}</div><div id="running"></div>
            """);
    }
}
