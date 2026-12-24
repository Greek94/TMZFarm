using FluentResults;

using MainCore.Features.AddFarm;
using MainCore.Infrasturecture.Entities;
using MainCore.Services;
using MainCore.Shared.Errors;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;

namespace MainCore.Test.Features
{
    /// <summary>Runs the farm list steps against small copies of the game pages.</summary>
    public sealed class AddFarmTests(PlaywrightFixture fixture) : IClassFixture<PlaywrightFixture>, IAsyncLifetime
    {
        private const string Site = "https://game.test";

        private readonly IChromeBrowser _browser = Substitute.For<IChromeBrowser>();
        private readonly List<string> _saved = [];
        private IHost _host = null!;
        private IBrowserContext _context = null!;
        private IPage _page = null!;

        public async ValueTask InitializeAsync()
        {
            _host = AppMixins.GetHostBuilder().Build();
            _context = await fixture.Browser.NewContextAsync();
            _page = await _context.NewPageAsync();
            _browser.CurrentPage.Returns(_page);
            _browser.Click(Arg.Any<ILocator>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.Arg<ILocator>().ClickAsync(new() { Timeout = 5000 });
                return Result.Ok();
            });
            _browser.Input(Arg.Any<ILocator>(), Arg.Any<string>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.ArgAt<ILocator>(0).FillAsync(call.ArgAt<string>(1), new() { Timeout = 5000 });
                return Result.Ok();
            });
        }

        public async ValueTask DisposeAsync()
        {
            await _context.CloseAsync();
            _host.Dispose();
        }

        private static FarmListInfo List(string name, int count, string village = "A", int max = 100) => new(1, village, name, count, max);

        [Fact]
        public void ListWithRoomIsUsedInOrder()
        {
            FarmListRules.FindFree([List("Statistik 2", 5), List("Statistik", 99)], "A")!.Name.ShouldBe("Statistik");
            FarmListRules.FindFree([List("Statistik 2", 5), List("Statistik", 100)], "A")!.Name.ShouldBe("Statistik 2");
        }

        [Fact]
        public void FullListsAndListsOfOthersAreNotUsed()
        {
            FarmListRules.FindFree([List("Statistik", 100), List("Mine", 3), List("Statistik 2", 0, "B"), List("Statistik x", 0)], "A").ShouldBeNull();
        }

        [Fact]
        public void NewListGetsTheFirstFreeName()
        {
            FarmListRules.GetNewName([]).ShouldBe("Statistik");
            FarmListRules.GetNewName([List("Mine", 1), List("Statistik", 100), List("Statistik 3", 1)]).ShouldBe("Statistik 2");
            FarmListRules.CanCreate(99, 100).ShouldBeTrue();
            FarmListRules.CanCreate(100, 100).ShouldBeFalse();
        }

        [Theory]
        [InlineData(-27, -104, 119.1)]
        [InlineData(110, 111, 239.3)] // over the edge of the map
        [InlineData(-133, 94, 171.3)]
        public void DistanceIsTheSameAsInTheGame(int x, int y, double distance)
        {
            FarmListRules.Distance(-143, -77, x, y).ShouldBe(distance, 0.05);
        }

        [Fact]
        public async Task FarmListPageIsRead()
        {
            await _page.SetContentAsync(FarmPage("1", ListHtml(5314, "Statistik", 30, "\u202d30\u202c/\u202d100\u202c") + ListHtml(5, "Closed", 40, null)));

            var lists = await _page.GetFarmLists();

            lists.ShouldBe([new(5314, "A", "Statistik", 30, 100), new(5, "A", "Closed", 40, 100)]);
            (await _page.GetFarmListLimit()).ShouldBe((1, 100));
        }

        [Fact]
        public async Task NewListIsCreatedWhenTheOldOneIsFull()
        {
            await _page.SetContentAsync(FarmPage("1", ListHtml(5314, "Statistik", 100, "100/100")));

            var result = await Prepare();

            result.Value.ShouldBe(new(77, "A", "Statistik 2", 0, 100));
            (await _page.EvaluateAsync<string>("() => window.created")).ShouldBe("Statistik 2/17848/t4=5");
        }

        [Fact]
        public async Task NoListIsCreatedOverTheLimitOfTheAccount()
        {
            await _page.SetContentAsync(FarmPage("100", ListHtml(5314, "Statistik", 100, "100/100")));

            (await Prepare()).HasError<Skip>().ShouldBeTrue();

            (await _page.EvaluateAsync<bool>("() => window.created === undefined")).ShouldBeTrue();
        }

        [Fact]
        public async Task EveryVillageOfThePlayerIsAddedInANewTab()
        {
            await OpenStatistics("");

            (await Add(limit: 10)).Value.ShouldBe(2);

            _saved.ShouldBe(["5314:-27|-104:5", "5314:-30|-100:5"]);
            _context.Pages.Count.ShouldBe(1);
        }

        [Fact]
        public async Task NotMoreThanTheRoomOfTheListIsAdded()
        {
            await OpenStatistics("");

            (await Add(limit: 1)).Value.ShouldBe(1);

            _saved.ShouldBe(["5314:-27|-104:5"]);
        }

        [Fact]
        public async Task KnownAndDistantVillagesAreLeftOut()
        {
            await OpenStatistics("<a id='crud-raidlist-button'>Edit <span class='farmListDetails'>(Statistik)</span></a>");

            (await Add(limit: 10)).Value.ShouldBe(0);
            (await Add(limit: 10, maxDistance: 50)).Value.ShouldBe(0);

            _saved.ShouldBeEmpty();
        }

        [Fact]
        public async Task FormWithoutTroopsIsNotSaved()
        {
            await OpenStatistics("", troops: 0);

            (await Add(limit: 10)).IsFailed.ShouldBeTrue();

            _saved.ShouldBeEmpty();
            _context.Pages.Count.ShouldBe(1);
        }

        private async Task<Result<FarmListInfo>> Prepare()
        {
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<PrepareFarmListCommand.Handler>()
                .HandleAsync(new(_browser, new VillageId(17848), "A", 4, 5), TestContext.Current.CancellationToken);
        }

        private async Task<Result<int>> Add(int limit, int maxDistance = 0)
        {
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<AddPlayerCommand.Handler>()
                .HandleAsync(new(_browser, _page.GetPlayerLinks().First, "Salma", new(5314, "A", "Statistik", 0, 100), -143, -77, maxDistance, limit), TestContext.Current.CancellationToken);
        }

        private static string ListHtml(int id, string name, int count, string? room) => $"""
            <div class="farmListWrapper"><div class="farmListHeader"><div class="dragAndDrop" data-list="{id}"></div>
            <div class="farmListName"><div class="name">{name}</div></div><div class="farmListStatus"><span>0/{count}&nbsp;being raided</span></div></div>
            {(room is null ? "" : $"<table><tr><td class='addTarget'><a>Add target</a>{room}</td></tr></table>")}</div>
            """;

        private static string FarmPage(string count, string lists) => $$"""
            <div id="rallyPointFarmList"><div class="villageWrapper"><div class="villageHeader"><div class="villageName">A</div></div><div id="lists">{{lists}}</div></div>
            <div class="farmListCount">Farm lists: <span>{{count}}</span>/<span>100</span></div>
            <button class="createFarmList" onclick="document.querySelector('.farmListDialog').style.display='block'">Create</button></div>
            <div class="farmListDialog" style="display:none"><input name="listName"><select name="villageId"><option></option><option value="17848">A</option></select>
            <input name="t4"><button class="save" onclick="save()">Create</button></div>
            <script>
            function save() {
                const read = name => document.querySelector(`.farmListDialog [name=${name}]`).value;
                window.created = read('listName') + '/' + read('villageId') + '/t4=' + read('t4');
                setTimeout(() => document.querySelector('#lists').insertAdjacentHTML('beforeend',
                    `<div class="farmListWrapper"><div data-list="77"></div><div class="farmListName"><div class="name">${read('listName')}</div></div><div class="farmListStatus">0/0</div></div>`), 300);
            }
            </script>
            """;

        private async Task OpenStatistics(string known, int troops = 5)
        {
            static string Row(int x, int y) => $"<tr><td class='name'><a href='/map?d={-x}'>V</a></td><td class='coordinates'><a href='/map?x={x}&amp;y={y}'>c</a></td></tr>";
            await _context.RouteAsync($"{Site}/**", async route =>
            {
                var uri = new Uri(route.Request.Url);
                var (x, y) = uri.Query == "?d=27" ? (-27, -104) : (-30, -100);
                if (uri.AbsolutePath == "/save") _saved.Add(Uri.UnescapeDataString(uri.Query[1..]));
                var body = uri.AbsolutePath switch
                {
                    "/stat" => "<div id='content'><table><tr><td class='pla'><a href='/profile'>Salma</a></td></tr></table></div>",
                    "/profile" => $"<table class='villages'><tbody>{Row(-27, -104)}{Row(-30, -100)}</tbody></table>",
                    "/map" => $$"""
                        <a id="crud-raidlist-button" onclick="document.body.append(document.querySelector('template').content.cloneNode(true))">Add to farm list</a>{{known}}
                        <template><div class="slotDialog"><select name="listId"><option></option><option value="5314">A - Statistik</option></select>
                        <input name="x" value="{{x}}"><input name="y" value="{{y}}"><input class="unitAmount" name="t1" value="0"><input class="unitAmount" name="t4" value="{{troops}}">
                        <button class="save" onclick="save()">Save</button></div></template>
                        <script>async function save() {
                            const read = name => document.querySelector(`.slotDialog [name=${name}]`).value;
                            await fetch(`/save?${read('listId')}:${read('x')}|${read('y')}:${read('t4')}`);
                            document.querySelector('.slotDialog').remove();
                        }</script>
                        """,
                    _ => "",
                };
                await route.FulfillAsync(new() { ContentType = "text/html", Body = body });
            });
            await _page.GotoAsync($"{Site}/stat");
        }
    }
}
