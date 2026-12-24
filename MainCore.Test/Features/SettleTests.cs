using FluentResults;

using MainCore.Features.Settle;
using MainCore.Infrasturecture.Entities;
using MainCore.Services;
using MainCore.Shared.Enums;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;

namespace MainCore.Test.Features
{
    /// <summary>Runs the real steps against small copies of the Residence, the map and the founding form.</summary>
    public sealed class SettleTests(PlaywrightFixture fixture) : IClassFixture<PlaywrightFixture>, IAsyncLifetime
    {
        private const string Site = "https://game.test";
        private const TroopEnums Settler = TroopEnums.EgyptianSettler;

        private readonly IChromeBrowser _browser = Substitute.For<IChromeBrowser>();
        private IHost _host = null!;
        private IPage _page = null!;

        public async ValueTask InitializeAsync()
        {
            _host = AppMixins.GetHostBuilder().Build();
            _page = await fixture.Browser.NewPageAsync();
            _browser.CurrentPage.Returns(_page);
            _browser.CurrentUrl.Returns(_ => _page.Url);
            _browser.Click(Arg.Any<ILocator>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.Arg<ILocator>().ClickAsync(new() { Timeout = 5000 });
                return Result.Ok();
            });
            _browser.Input(Arg.Any<ILocator>(), Arg.Any<string>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.Arg<ILocator>().FillAsync((string)call[1], new() { Timeout = 5000 });
                return Result.Ok();
            });
            _browser.Navigate(Arg.Any<string>()).Returns(async call =>
            {
                await _page.GotoAsync(call.Arg<string>());
                return Result.Ok();
            });
        }

        public async ValueTask DisposeAsync()
        {
            await _page.CloseAsync();
            _host.Dispose();
        }

        [Fact]
        public async Task PageWithoutFreeSlotIsRead()
        {
            await _page.SetContentAsync(Residence("""<div class="noExpansionSlot"> Expansion slot needed, next at Residence level 20 </div>""", 0));

            (await _page.GetSettlersAtHome(Settler)).ShouldBe(0);
            (await _page.GetSettlerInput(Settler).CountAsync()).ShouldBe(0);
            (await _page.GetNoSlotReason(Settler)).ShouldBe("Expansion slot needed, next at Residence level 20");
            (await _page.GetVillageLimit()).ShouldBe((15, 16));
            (await _page.GetSettlersAtHome(TroopEnums.GaulSettler)).ShouldBeNull();
        }

        [Theory]
        [InlineData(1, "1")]
        [InlineData(99, "")]
        public async Task OneSettlerIsTrainedInTheRightVillageOnly(int activeVillage, string pressed)
        {
            await _page.SetContentAsync(Residence("""<div class="cta"><input class="text" name="t10" value="0"> / <a href="#">&#x202d;7&#x202c;</a></div>""", 1, activeVillage));
            (await _page.GetMaxSettlers(Settler)).ShouldBe(7);

            using var scope = _host.Services.CreateScope();
            var trained = await scope.ServiceProvider.GetRequiredService<TrainSettlerCommand.Handler>()
                .HandleAsync(new(_browser, new VillageId(1), Settler), TestContext.Current.CancellationToken);

            trained.ShouldBe(pressed != "");
            (await _page.EvaluateAsync<string>("() => window.sent.join('|')")).ShouldBe(pressed);
            (await _page.GetSettlersInTraining(Settler)).ShouldBe(pressed == "" ? 0 : 1);
        }

        [Theory]
        [InlineData(true, 0)]
        [InlineData(false, 1)]
        public async Task VillageIsFoundedOnceAndNeverInPreview(bool previewOnly, int expected)
        {
            var founded = await ShowTile(3, 4, Link);

            (await Found(previewOnly)).ShouldBeTrue();

            founded().ShouldBe(expected);
            _page.Url.ShouldContain(previewOnly ? "eventType=10" : "/done");
            await _browser.DidNotReceive().Navigate(Arg.Any<string>());
        }

        [Theory]
        [InlineData(3, 4, """<span class="a arrow disabled" title="0/3 settlers available">Found new village</span>""")]
        [InlineData(3, 4, """<a href="//other.test/?eventType=10">Found new village</a>""")]
        [InlineData(3, 5, Link)]
        public async Task NothingIsFoundedWhereTheGameDoesNotOfferIt(int x, int y, string option)
        {
            var founded = await ShowTile(x, y, option);

            (await Found(previewOnly: false)).ShouldBeFalse();

            founded().ShouldBe(0);
            _page.Url.ShouldEndWith("/map");
        }

        [Fact]
        public void OnlyFoundingLinksOfTheGameAreUsed()
        {
            MainCore.Features.Settle.Parsers.IsFoundLink("/building?id=16&tt=2&eventType=10&targetMapId=5").ShouldBeTrue();
            MainCore.Features.Settle.Parsers.IsFoundLink("/building?id=16&tt=2&eventType=100").ShouldBeFalse();
            MainCore.Features.Settle.Parsers.IsFoundLink("//other.test/?eventType=10").ShouldBeFalse();
            MainCore.Features.Settle.Parsers.IsFoundLink("https://other.test/?eventType=10").ShouldBeFalse();
            MainCore.Features.Settle.Parsers.IsFoundLink(null).ShouldBeFalse();
        }

        [Fact]
        public void VillageSavesUntilTheReserveEnds()
        {
            var reserve = new SettlerReserve();
            var (village, other, now) = (new VillageId(1), new VillageId(2), DateTime.Now);
            reserve.IsSaving(village, now).ShouldBeFalse();

            reserve.Start(village, now);
            reserve.IsSaving(village, now.AddMinutes(44)).ShouldBeTrue();
            reserve.IsSaving(other, now).ShouldBeFalse();
            reserve.IsSaving(village, now.AddMinutes(46)).ShouldBeFalse();
            reserve.Hold(village, Substitute.For<Serilog.ILogger>()).ShouldNotBeNull().IsFailed.ShouldBeTrue();

            reserve.End(village);
            reserve.Hold(village, Substitute.For<Serilog.ILogger>()).ShouldBeNull();
        }

        [Fact]
        public void OnlyFreeValleysAreRead()
        {
            const string json = """
                {"tiles":[
                {"position":{"x":-65,"y":-16},"title":"{k.vt} {k.f2}","text":""},
                {"position":{"x":"3","y":"4"},"title":"{k.vt} {k.f6}"},
                {"position":{"x":1,"y":1},"title":"{k.dt} {k.vt} {k.f6}","did":7,"uid":8},
                {"position":{"x":2,"y":2},"title":"{k.fo}"},
                {"position":{"x":2,"y":3},"title":"Sea"}]}
                """;

            ValleyFinder.ReadValleys(System.Text.Json.JsonDocument.Parse(json).RootElement).ShouldBe([new(-65, -16, ValleyEnums.V3456), new(3, 4, ValleyEnums.V11115)]);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(10)]
        [InlineData(30)]
        public void BlocksCoverTheWholeCircle(int radius)
        {
            var blocks = ValleyFinder.GetBlocks(-62, -20, radius);

            for (var x = -62 - radius; x <= -62 + radius; x++)
            {
                for (var y = -20 - radius; y <= -20 + radius; y++)
                {
                    var distance = ValleyFinder.Distance(-62, -20, x, y);
                    if (distance > radius) continue;
                    blocks.ShouldContain(b => Math.Abs(b.X - x) <= 5 && Math.Abs(b.Y - y) <= 4 && b.Nearest <= distance);
                }
            }
        }

        [Fact]
        public async Task NearestValleyOfTheTypeIsFoundWithFewRequests()
        {
            var requests = 0;
            Task<IEnumerable<Valley>> Read(int x, int y)
            {
                requests++;
                return Task.FromResult<IEnumerable<Valley>>([new(1, 0, ValleyEnums.V3456), new(4, 0, ValleyEnums.V4446), new(0, 3, ValleyEnums.V4446)]);
            }

            (await ValleyFinder.FindNearest(0, 0, 30, ValleyEnums.V4446, Read)).ShouldBe(new(0, 3, ValleyEnums.V4446));
            requests.ShouldBe(1);
            (await ValleyFinder.FindNearest(0, 0, 30, ValleyEnums.Any, Read)).ShouldBe(new(1, 0, ValleyEnums.V3456));
            (await ValleyFinder.FindNearest(0, 0, 2, ValleyEnums.V4446, Read)).ShouldBeNull();
        }

        [Fact]
        public void SettlerFollowsTheTribe()
        {
            TribeEnums.Romans.GetSettler().ShouldBe(TroopEnums.RomanSettler);
            TribeEnums.Gauls.GetSettler().ShouldBe(TroopEnums.GaulSettler);
            TribeEnums.Egyptians.GetSettler().ShouldBe(TroopEnums.EgyptianSettler);
            TribeEnums.Spartan.GetSettler().ShouldBe(TroopEnums.SpartanSettler);
            TribeEnums.Any.GetSettler().ShouldBe(TroopEnums.None);
        }

        private const string Link = """<a class="a arrow" href="/building?id=16&amp;tt=2&amp;eventType=10&amp;targetMapId=5">Found new village</a>""";

        private async Task<bool> Found(bool previewOnly)
        {
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<FoundVillageCommand.Handler>()
                .HandleAsync(new(_browser, new VillageId(1), 3, 4, previewOnly), TestContext.Current.CancellationToken);
        }

        /// <summary>Shows the open details of a tile. Returns how many times a village was founded.</summary>
        private async Task<Func<int>> ShowTile(int x, int y, string option)
        {
            var founded = 0;
            await _page.RouteAsync($"{Site}/**", async route =>
            {
                var url = route.Request.Url;
                if (url.Contains("/done")) founded++;
                var body = url.EndsWith("/map") ? $"""<div id="tileDetails"><h1>Valley <span class="coordinateX">({x}</span>|<span class="coordinateY">{y})</span></h1>{option}</div>"""
                    : url.Contains("eventType=10") ? Villages(1) + """<div id="content"><form action="/done"><button class="green">Found new village</button></form></div>"""
                    : Villages(1);
                await route.FulfillAsync(new() { Body = body, ContentType = "text/html" });
            });
            await _page.GotoAsync($"{Site}/map");
            return () => founded;
        }

        private static string Villages(int active) => $"""
            <div id="sidebarBoxVillageList"><div class="expansionSlotInfo"><span class="slots">&#x202d;&#x202d;15&#x202c;/&#x202d;16&#x202c;&#x202c;</span></div>
            <div class="listEntry village {(active == 1 ? "active" : "")}" data-did="1">Home</div></div>
            """;

        private static string Residence(string settlerPart, int atHome, int active = 1) => Villages(active) + $$"""
            <script>
            window.sent = [];
            function train() { sent.push(document.getElementsByName('t10')[0].value); setTimeout(() => running.innerHTML = '<table class="under_progress"><tbody><tr><td class="desc"><img class="unit u60"> 1 Settler</td></tr></tbody></table>', 500); }
            </script>
            <div class="action troop troopt9"><div class="tit"><img class="unit u59"><span class="furtherInfo">(present 5)</span></div><div class="cta"><input class="text" name="t9"></div></div>
            <div class="action troop troopt10"><div class="tit"><img class="unit u60"><span class="furtherInfo">(present {{atHome}})</span></div>{{settlerPart}}</div>
            <button id="s1" class="textButtonV1 green startTraining" onclick="train()">Train</button><div id="running"></div>
            """;
    }
}
