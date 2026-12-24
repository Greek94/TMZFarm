using FluentResults;

using MainCore.Features.Login;
using MainCore.Features.Update;
using MainCore.Infrasturecture;
using MainCore.Infrasturecture.Entities;
using MainCore.Services;
using MainCore.Shared.Enums;
using MainCore.Shared.Errors;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;

namespace MainCore.Test.Features
{
    /// <summary>Runs the avatar switch against a small copy of the game's menu.</summary>
    public sealed class SitterTests(PlaywrightFixture fixture) : IClassFixture<PlaywrightFixture>, IAsyncLifetime
    {
        private static readonly AccountId Account = new(1);

        private readonly SqliteConnection _connection = new("DataSource=:memory:");
        private readonly IChromeBrowser _browser = Substitute.For<IChromeBrowser>();
        private IHost _host = null!;
        private IPage _page = null!;

        public async ValueTask InitializeAsync()
        {
            await _connection.OpenAsync(TestContext.Current.CancellationToken);
            _host = AppMixins.GetHostBuilder()
                .ConfigureServices(services =>
                {
                    services.RemoveAll<IDbContextFactory<AppDbContext>>();
                    services.AddSingleton<IDbContextFactory<AppDbContext>>(new ContextFactory(_connection));
                })
                .Build();
            _page = await fixture.Browser.NewPageAsync();
            _browser.CurrentPage.Returns(_page);
            _browser.AccountId.Returns(Account);
            _browser.Click(Arg.Any<ILocator>(), Arg.Any<string?>()).Returns(async call =>
            {
                await call.Arg<ILocator>().ClickAsync(new() { Timeout = 5000 });
                return Result.Ok();
            });
            _browser.Wait(Arg.Any<ILocator>(), Arg.Any<string?>()).Returns(async call =>
            {
                try
                {
                    await call.Arg<ILocator>().WaitForAsync(new() { Timeout = 1500 });
                    return Result.Ok();
                }
                catch (TimeoutException)
                {
                    return Retry.Error;
                }
            });

            using var context = CreateContext();
            context.Database.EnsureCreated();
            context.Add(new Account { Id = Account.Value, Username = "Friend", Server = "https://example.test" });
            context.SaveChanges();
            context.FillAccountSettings();
        }

        public async ValueTask DisposeAsync()
        {
            await _page.CloseAsync();
            _host.Dispose();
            await _connection.DisposeAsync();
        }

        [Theory]
        [InlineData("Friend")]
        [InlineData(" friend ")]
        public async Task SwitchesToTheNamedAvatar(string avatar)
        {
            await ShowMenu("Friend2", "Friend");

            (await Switch(avatar)).IsSuccess.ShouldBeTrue();

            (await _page.GetPlayerName()).ShouldBe("Friend");
            (await Pressed()).ShouldBe("Friend");
        }

        [Fact]
        public async Task NothingIsPressedWhenAlreadyPlaying()
        {
            await ShowMenu("Friend");

            (await Switch("me")).IsSuccess.ShouldBeTrue();

            (await Pressed()).ShouldBe("");
        }

        [Fact]
        public async Task StopsWhenTheAvatarIsNotListed()
        {
            await ShowMenu("Friend2");

            (await Switch("Friend")).HasError<Stop>().ShouldBeTrue();

            (await Pressed()).ShouldBe("");
        }

        [Fact]
        public async Task RetriesWhenNobodyIsListed()
        {
            await ShowMenu();

            (await Switch("Friend")).HasError<Retry>().ShouldBeTrue();
        }

        [Fact]
        public async Task RetriesWhenTheGameDoesNotSwitch()
        {
            await ShowMenu("Friend");
            await _page.EvaluateAsync("() => { window.broken = true; }");

            (await Switch("Friend")).HasError<Retry>().ShouldBeTrue();
        }

        [Theory]
        [InlineData(true, "me", 0)]
        [InlineData(true, "", 0)]
        [InlineData(true, "Friend", 1)]
        [InlineData(false, "me", 1)]
        public async Task VillagesAreSavedOnlyForTheRightAvatar(bool isSitter, string shown, int villages)
        {
            using (var context = CreateContext())
            {
                context.AccountsSetting
                    .Where(x => x.Setting == AccountSettingEnums.PlayAsSitter)
                    .ExecuteUpdate(x => x.SetProperty(x => x.Value, isSitter ? 1 : 0));
            }
            await _page.SetContentAsync($$$"""
                <div class="playerName">{{{shown}}}</div>
                <div id="sidebarAfterContent"><div class="sidebarBoxWrapper"><script type="text/plain">
                render({ viewData: {"ownPlayer":{"tribeId":1,"village":{"id":10},"villageList":[{"id":10,"name":"A","x":1,"y":2}]}} });
                </script></div></div>
                """);

            using var scope = _host.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<UpdateAccountInfoCommand.Handler>()
                .HandleAsync(new(_browser), TestContext.Current.CancellationToken);

            using var result = CreateContext();
            result.Villages.Count().ShouldBe(villages);
        }

        private async Task<Result> Switch(string avatar)
        {
            using var scope = _host.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<SwitchAvatarCommand.Handler>()
                .HandleAsync(new(_browser, avatar), TestContext.Current.CancellationToken);
        }

        private Task<string> Pressed() => _page.EvaluateAsync<string>("() => window.pressed.join()");

        private Task ShowMenu(params string[] avatars) => _page.SetContentAsync($$"""
            <script>
            window.pressed = [];
            function toggle() {
                document.querySelector('#outOfGame .avatarSelection').classList.toggle('open');
                setTimeout(() => document.querySelector('.avatarSittings').innerHTML = `{{string.Concat(avatars.Select(x => $"<a class=\"sitting \" onclick=\"play('{x}')\"><span class=\"name\">{x}</span><span class=\"slot slot1\">I</span></a>"))}}`, 200);
            }
            function play(name) { pressed.push(name); if (!window.broken) setTimeout(() => document.querySelector('.playerName').textContent = name, 200); }
            </script>
            <div class="playerName">me</div>
            <nav id="outOfGame">
              <a class="layoutButton avatarSwitch switchAvatar" onclick="toggle()">Switch</a>
              <div class="avatarSelection"><div class="avatarSittings"></div></div>
            </nav>
            """);

        private AppDbContext CreateContext() => new ContextFactory(_connection).CreateDbContext();

        private sealed class ContextFactory(SqliteConnection connection) : IDbContextFactory<AppDbContext>
        {
            public AppDbContext CreateDbContext() =>
                new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        }
    }
}
