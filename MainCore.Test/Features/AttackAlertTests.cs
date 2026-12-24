using System.Collections.Concurrent;

using MainCore.Features.CheckAttack;
using MainCore.Features.Update;
using MainCore.Infrasturecture;
using MainCore.Infrasturecture.Entities;
using MainCore.Infrasturecture.Extensions;
using MainCore.Services;
using MainCore.Shared.Enums;
using MainCore.Shared.Notifications;

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Playwright;

namespace MainCore.Test.Features
{
    /// <summary>Runs the real page script, command and database together.</summary>
    public sealed class AttackAlertTests : IClassFixture<PlaywrightFixture>, IAsyncLifetime
    {
        private const int Watched = 10;
        private const int Unwatched = 20;

        private static readonly AccountId Account = new(1);

        private readonly PlaywrightFixture _fixture;
        private readonly SqliteConnection _connection = new("DataSource=:memory:");
        private readonly ConcurrentQueue<AttackDetected> _alerts = [];
        private readonly IChromeBrowser _browser = Substitute.For<IChromeBrowser>();
        private IHost _host = null!;
        private IPage _page = null!;

        public AttackAlertTests(PlaywrightFixture fixture)
        {
            _fixture = fixture;
        }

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

            _host.Services.GetRequiredService<RxQueue>().RegisterHandler<AttackDetected>(_alerts.Enqueue);

            _page = await _fixture.Browser.NewPageAsync();
            _browser.CurrentPage.Returns(_page);
            _browser.AccountId.Returns(Account);

            using var context = CreateContext();
            context.Database.EnsureCreated();
            context.Add(new Account { Id = Account.Value, Username = "player", Server = "https://example.test" });
            context.SaveChanges();
            context.FillAccountSettings();

            // The alert is off for new villages in this program
            await ShowPage("0");
            context.SaveVillageSetting(new VillageId(Watched), new() { [VillageSettingEnums.AttackAlertEnable] = 1 });
        }

        public async ValueTask DisposeAsync()
        {
            await _page.CloseAsync();
            _host.Dispose();
            await _connection.DisposeAsync();
        }

        [Fact]
        public async Task AttackIsReportedOnceUntilANewOneComes()
        {
            await ShowPage("1");
            await ShowPage("1");
            await ShowPage("3");
            await ShowPage("0");

            await WaitForAlerts(2);
            _alerts.ShouldBe([
                new AttackDetected("player", "O'Village", 1, 1, true),
                new AttackDetected("player", "O'Village", 2, 3, true)]);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("null")]
        [InlineData(null)]
        public async Task NoAttackOrUnknownIsNotReported(string? amount)
        {
            await ShowPage(amount);

            await WaitForAlerts(0);
        }

        [Fact]
        public async Task UnknownAmountDoesNotRepeatTheAlert()
        {
            await ShowPage("1");
            await ShowPage("null");
            await ShowPage("1");

            await WaitForAlerts(1);
        }

        [Fact]
        public async Task UnwatchedVillageIsNotReported()
        {
            await ShowPage("0");
            SetAlert(Unwatched, false);

            await ShowPage("0", unwatched: "2");

            await WaitForAlerts(0);
        }

        [Fact]
        public async Task CheckIsScheduledWithinTheInterval()
        {
            var start = DateTime.Now;
            await ShowPage("0");

            var task = _host.Services.GetRequiredService<TaskManager>()
                .GetTaskList(Account)
                .OfType<CheckAttackTask.Task>()
                .ShouldHaveSingleItem();
            task.ExecuteAt.ShouldBeInRange(start.AddMinutes(5), DateTime.Now.AddMinutes(10));
        }

        [Fact]
        public async Task CheckIsNotScheduledWhenNoVillageIsWatched()
        {
            await ShowPage("0");
            var taskManager = _host.Services.GetRequiredService<TaskManager>();
            taskManager.Remove<CheckAttackTask.Task>(Account);
            SetAlert(Watched, false);
            SetAlert(Unwatched, false);

            await ShowPage("0");

            taskManager.IsExist<CheckAttackTask.Task>(Account).ShouldBeFalse();
        }

        private async Task ShowPage(string? amount, string unwatched = "0")
        {
            static string Amount(string? value) => value is null ? "" : $",\"incomingAttacksAmount\":{value}";

            await _page.SetContentAsync($$$$"""
                <div id="sidebarAfterContent"><div class="sidebarBoxWrapper"><script type="text/plain">
                render({ viewData: {"ownPlayer":{"tribeId":1,"village":{"id":{{{{Watched}}}}},"villageList":[
                    {"id":{{{{Watched}}}},"name":"O&#39;Village","x":1,"y":2{{{{Amount(amount)}}}}},
                    {"name":"group","villages":[{"id":{{{{Unwatched}}}},"name":"Other","x":3,"y":4{{{{Amount(unwatched)}}}}}]}
                ]}} });
                </script></div></div>
                """);

            using var scope = _host.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<UpdateAccountInfoCommand.Handler>()
                .HandleAsync(new(_browser), TestContext.Current.CancellationToken);
        }

        /// <summary>Alerts arrive on another thread: wait for them, then make sure there are no more.</summary>
        private async Task WaitForAlerts(int count)
        {
            for (var i = 0; i < 50 && _alerts.Count < count; i++) await Task.Delay(100, TestContext.Current.CancellationToken);
            await Task.Delay(300, TestContext.Current.CancellationToken);
            _alerts.Count.ShouldBe(count);
        }

        private void SetAlert(int villageId, bool enable)
        {
            using var context = CreateContext();
            context.SaveVillageSetting(new VillageId(villageId), new() { [VillageSettingEnums.AttackAlertEnable] = enable ? 1 : 0 });
        }

        private AppDbContext CreateContext() => new ContextFactory(_connection).CreateDbContext();

        private sealed class ContextFactory(SqliteConnection connection) : IDbContextFactory<AppDbContext>
        {
            public AppDbContext CreateDbContext() =>
                new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        }
    }
}
