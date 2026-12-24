using FluentResults;

using MainCore.Features.StartFarmList;
using MainCore.Infrasturecture.Entities;
using MainCore.Services;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;

namespace MainCore.Test.Features
{
    /// <summary>Runs the choice of targets against a small copy of the farm list page.</summary>
    public sealed class SmartFarmTests(PlaywrightFixture fixture) : IClassFixture<PlaywrightFixture>, IAsyncLifetime
    {
        private static readonly FarmId Peta = new(7);
        private static readonly FarmRules Rules = new(20, TimeSpan.FromHours(6));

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
            _browser.Wait(Arg.Any<ILocator>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.Arg<ILocator>().WaitForAsync(new() { Timeout = 5000 });
                return Result.Ok();
            });
        }

        public async ValueTask DisposeAsync()
        {
            await _page.CloseAsync();
            _host.Dispose();
        }

        private static FarmTarget Target(int bounty, bool losses = false, bool underWay = false, string report = "/report?id=1")
            => new(1, "V", true, false, underWay, losses, report, bounty);

        [Fact]
        public void LastRaidDecides()
        {
            var now = DateTime.Now;
            Rules.Choose(Target(-1, report: ""), new(), now).ShouldBe(FarmChoice.Raid);
            Rules.Choose(Target(20), new(), now).ShouldBe(FarmChoice.Raid);
            Rules.Choose(Target(19), new(), now).ShouldBe(FarmChoice.Rest);
            Rules.Choose(Target(300, losses: true), new(), now).ShouldBe(FarmChoice.SwitchOff);
            Rules.Choose(Target(300, losses: true, underWay: true), new(), now).ShouldBe(FarmChoice.UnderWay);
        }

        [Fact]
        public void PoorTargetRestsOnceForEachReport()
        {
            var memory = new FarmMemory();
            var now = DateTime.Now;

            Rules.Choose(Target(0), memory, now).ShouldBe(FarmChoice.Rest);
            Rules.Choose(Target(0), memory, now.AddHours(5)).ShouldBe(FarmChoice.Rest);
            Rules.Choose(Target(0), memory, now.AddHours(6)).ShouldBe(FarmChoice.Raid);
            Rules.Choose(Target(0, report: "/report?id=2"), memory, now.AddHours(7)).ShouldBe(FarmChoice.Rest);
        }

        [Fact]
        public void TargetSwitchedOnAgainIsNotSwitchedOffForTheSameReport()
        {
            var memory = new FarmMemory();
            memory.SetHandled(1, "/report?id=1");

            Rules.Choose(Target(0, losses: true), memory, DateTime.Now).ShouldBe(FarmChoice.Raid);
            Rules.Choose(Target(0, losses: true, report: "/report?id=2"), memory, DateTime.Now).ShouldBe(FarmChoice.SwitchOff);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task OnlyGoodTargetsAreStarted(bool expanded)
        {
            await Show(expanded,
                Row(1, "attack_won_withoutLosses_small", 375), Row(2, "attack_won_withoutLosses_small", 0), Row(3, "attack_won_withLosses_small", 300),
                Row(4, "", 0), Row(5, "attack_won_withoutLosses_small", 90, underWay: true), Row(6, "attack_won_withoutLosses_small", 90, active: false),
                Row(7, "attack_won_withoutLosses_small", 21), Row(8, "attack_won_withoutLosses_small", 22), Row(9, "attack_lost_withLosses_small", 0));

            (await Select()).Value.ShouldBe(4);

            (await Sent()).ShouldBe("1,4,7,8");
            (await _page.EvaluateAsync<string>("() => off.join()")).ShouldBe("3,9");
        }

        [Fact]
        public async Task FewTargetsAreTickedOneByOne()
        {
            await Show(true, Row(1, "attack_won_withoutLosses_small", 0), Row(2, "attack_won_withoutLosses_small", 0), Row(3, "attack_won_withoutLosses_small", 50));

            (await Select()).Value.ShouldBe(1);

            (await Sent()).ShouldBe("3");
            await _browser.Received(1).Click(Arg.Any<ILocator>(), Arg.Any<string?>());
        }

        [Fact]
        public async Task NothingIsTickedWhenAllRest()
        {
            await Show(true, Row(1, "attack_won_withoutLosses_small", 0));

            (await Select()).Value.ShouldBe(0);
        }

        private async Task<Result<int>> Select()
        {
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<SelectTargetsCommand.Handler>()
                .HandleAsync(new(_browser, Peta, "Peta", Rules), TestContext.Current.CancellationToken);
        }

        /// <summary>The targets the start button of the game would send to.</summary>
        private Task<string> Sent() => _page.EvaluateAsync<string>("() => [...document.querySelectorAll('#peta tr.slot:not(.disabled) td.selection input:checked')].map(x => x.dataset.slotId).join()");

        private static string Row(int id, string state, int bounty, bool underWay = false, bool active = true) => $"""
            <tr class="slot{(active ? "" : " disabled")}"><td class="selection"><label class="checkbox"><input data-slot-id="{id}" type="checkbox" name="selectOne"></label></td>
            <td class="state">{(underWay ? "<i class='attack_small'></i>" : "")}</td><td class="target"><a><span>V{id}</span></a></td>
            <td class="lastRaid">{(state == "" ? "" : $"<a class='lastRaidReport ' href='/report?id={id}'><i class='lastRaidState {state}'></i><span class='value'>08:21:11</span></a><div class='lastRaidBounty'><span class='value'>\u202d{bounty}\u202c</span></div><div class='averageRaidBounty'><span class='value'>999</span></div>")}</td>
            <td class="openContextMenu"><a onclick="menu(this)">menu</a></td></tr>
            """;

        private Task Show(bool expanded, params string[] rows) => _page.SetContentAsync($$"""
            <div id="rallyPointFarmList">
            <div class="farmListWrapper expanded"><div class="farmListHeader"><div class="dragAndDrop" data-list="6"></div></div><table><tr class="slot"><td class="selection"><label><input data-slot-id="1" type="checkbox"></label></td></tr></table></div>
            <div id="peta" class="farmListWrapper{{(expanded ? " expanded" : "")}}"><div class="farmListHeader"><div class="dragAndDrop" data-list="7"></div><a class="expandCollapse" onclick="expand()">v</a></div>
            <template>{{"<table><thead><tr><th><label><input type='checkbox' name='selectAll' onchange='all(this.checked)'></label></th></tr></thead><tbody>" + string.Join("", rows) + "</tbody><tfoot><tr><td><label><input type='checkbox' name='selectAll'></label></td></tr></tfoot></table>"}}</template></div></div>
            <script>
            const off = [], list = document.querySelector('#peta');
            const fill = () => list.append(list.querySelector('template').content.cloneNode(true));
            function expand() { list.classList.add('expanded'); fill(); }
            function all(on) { list.querySelectorAll('td.selection input').forEach(x => x.checked = on); }
            function menu(link) {
                const row = link.closest('tr');
                const wrapper = document.createElement('div');
                wrapper.className = 'contextMenu';
                wrapper.innerHTML = '<button class="edit">Edit</button><button class="deactivate">Deactivate</button><button class="delete">Delete</button>';
                wrapper.querySelector('.deactivate').onclick = () => { wrapper.remove(); off.push(row.querySelector('input').dataset.slotId); setTimeout(() => row.classList.add('disabled'), 300); };
                link.after(wrapper);
            }
            if (list.classList.contains('expanded')) fill();
            </script>
            """);
    }
}
