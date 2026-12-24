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
    /// <summary>Runs the map steps against a small copy of the map page.</summary>
    public sealed class AddFromMapTests(PlaywrightFixture fixture) : IClassFixture<PlaywrightFixture>, IAsyncLifetime
    {
        private const string Site = "https://game.test";
        private static readonly MapFilter Everyone = new(0, 300, false);
        private static readonly AccountId Account = new(1);

        private readonly IChromeBrowser _browser = Substitute.For<IChromeBrowser>();
        private readonly List<string> _saved = [];
        private readonly List<(int Added, int Done)> _progress = [];
        private IHost _host = null!;
        private IBrowserContext _context = null!;
        private IPage _page = null!;

        /// <summary>x, y, player id, player, population, alliance.</summary>
        private static readonly (int X, int Y, int Id, string Player, int Population, string Alliance)[] World =
        [
            (0, 0, 5, "Me", 500, "TT"),
            (1, 0, 5, "Me", 400, "TT"),
            (0, 1, 6, "Friend", 50, "TT"),
            (1, 1, 7, "Wing", 50, "TT+"),
            (2, 1, 1, "Natars", 50, ""),
            (0, 3, 8, "Big", 900, ""),
            (3, 0, 9, "A&amp;B", 80, ""),
            (0, 4, 10, "Known", 70, ""),
            (4, 3, 11, "Other", 60, "XX"),
            (0, -9, 12, "Far", 90, ""),
        ];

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
            _browser.Wait(Arg.Any<ILocator>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.Arg<ILocator>().WaitForAsync(new() { Timeout = 5000 });
                return Result.Ok();
            });
            await _context.RouteAsync($"{Site}/**", Answer);
            await _page.GotoAsync($"{Site}/map");
        }

        public async ValueTask DisposeAsync()
        {
            await _context.CloseAsync();
            _host.Dispose();
        }

        private static string Tiles(int centerX, int centerY)
        {
            var tiles = new List<string>();
            for (var x = centerX - 5; x <= centerX + 5; x++)
            {
                for (var y = centerY - 4; y <= centerY + 4; y++)
                {
                    var v = World.FirstOrDefault(v => v.X == x && v.Y == y);
                    tiles.Add(v.Player is null
                        ? $$"""{"position":{"x":{{x}},"y":{{y}}},"title":"{k.vt} {k.f7}","text":"x"}"""
                        : $$"""{"position":{"x":{{x}},"y":{{y}}},"uid":{{v.Id}},"did":9,"title":"{k.dt} V","text":"{k.regionTooltip} R<br />{k.spieler} {{v.Player}}<br />{k.einwohner} {{v.Population}}<br />{k.allianz} {{v.Alliance}}<br />{k.volk} {a.v1}"}""");
                }
            }
            return $$"""{"tiles":[{{string.Join(',', tiles)}}]}""";
        }

        private static MapTiles Read(params (int X, int Y)[] centers)
        {
            var tiles = new MapTiles();
            foreach (var (x, y) in centers) tiles.Add(Tiles(x, y));
            return tiles;
        }

        [Fact]
        public void OwnVillageIsReadFirst()
        {
            new MapTiles().Next(0, 0, 10, 0, Everyone).Block.ShouldBe((0, 0));
        }

        [Fact]
        public void NearestVillageIsFoundWithoutOwnFriendsNatarsAndBigOnes()
        {
            var tiles = Read((0, 0));

            var first = tiles.Next(0, 0, 10, 0, Everyone);
            first.Village.ShouldBe(new(3, 0, 9, "A&B", 80, ""));
            var second = tiles.Next(0, 0, 10, first.Index + 1, Everyone);
            second.Village!.Player.ShouldBe("Known");

            tiles.Next(0, 0, 10, 0, new(65, 75, false)).Village!.Player.ShouldBe("Known");
        }

        [Fact]
        public void OnlyPlayersWithoutAllianceWhenAsked()
        {
            var tiles = Read((0, 0), (11, 0), (-11, 0), (0, 9), (0, -9), (11, 9), (11, -9), (-11, 9), (-11, -9));

            Players(tiles, new(0, 0, true)).ShouldBe(["A&B", "Big", "Known", "Far"], ignoreOrder: true);
            Players(tiles, new(0, 0, false)).ShouldBe(["A&B", "Big", "Known", "Other", "Far"], ignoreOrder: true);
        }

        private static List<string> Players(MapTiles tiles, MapFilter filter)
        {
            var players = new List<string>();
            for (var done = 0; ;)
            {
                var next = tiles.Next(0, 0, 9, done, filter);
                next.Block.ShouldBeNull();
                if (next.Village is null) return players;
                players.Add(next.Village.Player);
                done = next.Index + 1;
            }
        }

        [Fact]
        public void UnknownTileIsReadBeforeAFartherVillage()
        {
            var tiles = Read((0, 0));
            var known = tiles.Next(0, 0, 10, 0, new(65, 75, false));

            tiles.Next(0, 0, 10, known.Index + 1, new(65, 75, false)).Block.ShouldNotBeNull();
        }

        [Fact]
        public void MapGoesOnBehindItsEdge()
        {
            var tiles = new MapTiles();
            tiles.Add("""{"tiles":[{"position":{"x":200,"y":0},"uid":5,"did":9,"text":"{k.spieler} Me<br />{k.einwohner} 5<br />{k.allianz} <br />"}]}""");
            tiles.Complete(200, 0);
            tiles.Complete(200, 9);
            tiles.Complete(200, -9);
            tiles.Complete(189, 0);

            tiles.IsKnown(-200, 0).ShouldBeTrue();
            tiles.Next(200, 0, 6, 0, Everyone).Block.ShouldBe((-190, 0));
        }

        [Fact]
        public void WingsOfTheAllianceAreFriends()
        {
            FarmListRules.IsFriend("TT", "TT+").ShouldBeTrue();
            FarmListRules.IsFriend("TT", "XTT").ShouldBeFalse();
            FarmListRules.IsFriend("", "TT").ShouldBeFalse();
            FarmListRules.FindFree([new(1, "A", "Statistik", 5, 100), new(2, "A", "Peta", 5, 100)], "A", FarmListRules.MapPrefix)!.Id.ShouldBe(2);
        }

        [Fact]
        public async Task VillagesAreAddedFromTheNearestAndKnownOnesAreLeftOut()
        {
            (await Add(radius: 9, limit: 10, Everyone)).Value.ShouldBeTrue();

            _saved.ShouldBe(["7:3|0:5", "7:4|3:5", "7:0|-9:5"]);
            _progress[^1].Added.ShouldBe(3);
        }

        [Fact]
        public async Task StopsAtTheLimitAndGoesOnFromThere()
        {
            (await Add(radius: 9, limit: 1, Everyone)).Value.ShouldBeFalse();
            _saved.ShouldBe(["7:3|0:5"]);

            (await Add(radius: 9, limit: 1, Everyone, _progress[^1].Done)).Value.ShouldBeFalse();
            _saved.ShouldBe(["7:3|0:5", "7:4|3:5"]);
        }

        private async Task<Result<bool>> Add(int radius, int limit, MapFilter filter, int done = 0)
        {
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<AddFromMapCommand.Handler>().HandleAsync(
                new(_browser, Account, 0, 0, radius, done, filter, new(7, "V", "Peta", 0, 100), limit, (added, d) => _progress.Add((added, d))), TestContext.Current.CancellationToken);
        }

        private async Task Answer(IRoute route)
        {
            var uri = new Uri(route.Request.Url);
            if (uri.AbsolutePath == "/save") _saved.Add(Uri.UnescapeDataString(uri.Query[1..]));
            if (uri.AbsolutePath == "/api/v1/map/position")
            {
                var center = uri.Query[1..].Split(',').Select(int.Parse).ToArray();
                await route.FulfillAsync(new() { ContentType = "application/json", Body = Tiles(center[0], center[1]) });
                return;
            }

            await route.FulfillAsync(new()
            {
                ContentType = "text/html",
                Body = uri.AbsolutePath != "/map" ? "" : """
                    <div id="navigation"><a class="map" onclick="return false">Map</a></div>
                    <div id="mapContainer" style="width:540px;height:400px;background:#ccc"></div>
                    <div id="mapCoordEnter"><input id="xCoordInputMap"><input id="yCoordInputMap"><button onclick="move()">OK</button></div>
                    <div id="dialogs"></div>
                    <script>
                    let x = 0, y = 0, seen = '';
                    const map = document.querySelector('#mapContainer');
                    function move() { x = +xCoordInputMap.value; y = +yCoordInputMap.value; seen = ''; }
                    map.addEventListener('mousemove', () => { if (seen === `${x},${y}`) return; seen = `${x},${y}`; fetch(`/api/v1/map/position?${x},${y}`); });
                    const sign = n => String(n).replace('-', '\u2212\u202d');
                    map.addEventListener('click', () => {
                        const known = x === 0 && y === 4 ? "<a id='crud-raidlist-button'>Edit <span class='farmListDetails'>(Peta)</span></a>" : '';
                        dialogs.innerHTML = `<div class="dialogVisible" style="position:fixed;inset:0;background:#fff"><div class="dialogCancelButton" onclick="dialogs.innerHTML=''">x</div>
                            <div id="tileDetails"><h1>V <span class="coordinateX">(\u202d${sign(x)}</span>|<span class="coordinateY">${sign(y)})</span></h1></div>
                            <a id="crud-raidlist-button" onclick="openSlot()">Add</a>${known}<div id="form"></div></div>`;
                    });
                    function openSlot() {
                        document.querySelector('#form').innerHTML = `<div class="slotDialog"><select name="listId"><option></option><option value="7">V - Peta</option></select>
                            <input name="x" value="${x}"><input name="y" value="${y}"><input class="unitAmount" name="t4" value="5"><button class="save" onclick="save()">Save</button></div>`;
                    }
                    async function save() {
                        const read = name => document.querySelector(`.slotDialog [name=${name}]`).value;
                        await fetch(`/save?${read('listId')}:${read('x')}|${read('y')}:${read('t4')}`);
                        document.querySelector('.slotDialog').remove();
                    }
                    </script>
                    """,
            });
        }
    }
}
