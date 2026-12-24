using FluentResults;

using MainCore.Features.TransferResource;
using MainCore.Infrasturecture.Entities;
using MainCore.Services;
using MainCore.Shared.Enums;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;

namespace MainCore.Test.Features
{
    /// <summary>Runs the real sending steps against a small copy of the Marketplace form.</summary>
    public sealed class SendResourcesTests(PlaywrightFixture fixture) : IClassFixture<PlaywrightFixture>, IAsyncLifetime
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
            _browser.Input(Arg.Any<ILocator>(), Arg.Any<string>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.Arg<ILocator>().FillAsync((string)call[1], new() { Timeout = 5000 });
                return Result.Ok();
            });
        }

        public async ValueTask DisposeAsync()
        {
            await _page.CloseAsync();
            _host.Dispose();
        }

        [Fact]
        public async Task MerchantsAreRead()
        {
            await ShowForm();

            (await _page.GetMerchants()).ShouldBe((4, 22_800));
        }

        [Fact]
        public async Task ShipmentIsSentOnce()
        {
            await ShowForm();

            var arrival = await Send(previewOnly: false);

            arrival.ShouldNotBeNull();
            arrival.Value.ShouldBeInRange(DateTime.Now.AddMinutes(26 * 60 + 46), DateTime.Now.AddMinutes(26 * 60 + 48));
            (await Sent()).ShouldBe("1000,2000,300,0,-62,-20");
        }

        [Fact]
        public async Task PreviewNeverPressesSend()
        {
            await ShowForm();

            (await Send(previewOnly: true)).ShouldNotBeNull();

            (await Sent()).ShouldBe("");
        }

        [Fact]
        public async Task NothingIsSentFromAnotherVillage()
        {
            await ShowForm(activeVillage: 99);

            (await Send(previewOnly: false)).ShouldBeNull();

            (await Sent()).ShouldBe("");
        }

        [Fact]
        public async Task NothingIsSentWhenTheGameFindsNoVillage()
        {
            await ShowForm(known: false);

            (await Send(previewOnly: false)).ShouldBeNull();

            (await Sent()).ShouldBe("");
        }

        [Fact]
        public async Task NothingIsSentWhenTheGameChangesTheAmount()
        {
            await ShowForm(total: 1_000);

            (await Send(previewOnly: false)).ShouldBeNull();

            (await Sent()).ShouldBe("");
        }

        private async Task<DateTime?> Send(bool previewOnly)
        {
            var from = new TransferVillage(new VillageId(1), "From", 0, 0, TransferRoleEnums.Supplier);
            var to = new TransferVillage(new VillageId(2), "To", -62, -20, TransferRoleEnums.Receiver);
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<SendResourcesCommand.Handler>()
                .HandleAsync(new(_browser, new(from, to, new(1000, 2000, 300, 0)), previewOnly), TestContext.Current.CancellationToken);
        }

        private Task<string> Sent() => _page.EvaluateAsync<string>("() => window.sent.join('|')");

        /// <summary>The numbers carry the invisible direction marks the game puts around them.</summary>
        private Task ShowForm(int activeVillage = 1, int total = 3_300, bool known = true) => _page.SetContentAsync($$"""
            <script>
            window.sent = [];
            const names = ['lumber', 'clay', 'iron', 'crop', 'x', 'y'];
            function lookup() { send.disabled = false; if ({{(known ? "true" : "false")}}) setTimeout(() => duration.textContent = '26:47:00', 800); }
            function press() { sent.push(names.map(n => document.getElementsByName(n)[0].value).join()); setTimeout(() => outgoing.textContent = '1', 500); }
            </script>
            <div id="sidebarBoxVillageList"><div class="listEntry village {{(activeVillage == 1 ? "active" : "")}}" data-did="1">From</div></div>
            <div id="marketplaceSendResources">
              <div class="merchantsInformation"><div class="available">Merchants: <span class="value">&#x202d;&#x202d;4&#x202c;/&#x202d;20&#x202c;&#x202c;</span></div><div class="capacity">Capacity: <span class="value">22800</span></div></div>
              <input name="x"><input name="y" onblur="lookup()"><div class="targetWrapper"><div class="duration">Duration: <span class="value" id="duration">-</span></div></div>
              <input name="lumber"><input name="clay"><input name="iron"><input name="crop">
              <div class="summary"><div>Total: <span class="nominator">&#x202d;{{total:N0}}&#x202c;</span> / <span class="denominator">91,200</span></div><div>Merchants: <span class="nominator">1</span></div></div>
              <button id="send" class="send green" disabled onclick="press()">Send resources</button>
              <div class="group"><div class="totalCount">7</div></div><div class="group"><div class="totalCount" id="outgoing">0</div></div>
            </div>
            """);
    }
}
