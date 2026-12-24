using MainCore.Features.AddFarm;
using MainCore.Features.Update;
using MainCore.UI.Models.Output;
using MainCore.UI.ViewModels.Abstract;
using MainCore.UI.ViewModels.UserControls;

using Splat;

namespace MainCore.UI.ViewModels.Tabs
{
    using MainCore.UI.Stores;

    using ReactiveUI.Primitives;
    using ReactiveUI.Primitives.Signals;

    /// <summary>Adds farms from the statistics.</summary>
    [RegisterSingleton<FarmingViewModel>]
    public partial class FarmingViewModel : AccountTabViewModelBase
    {
        public ListBoxItemViewModel FarmLists { get; } = new();
        public AddFarmInputViewModel AddFarmInput { get; } = new();

        private readonly IDbContextFactory<AppDbContext> _contextFactory;
        private readonly TaskManager _taskManager;

        public FarmingViewModel(DialogService dialogService, TaskManager taskManager, RxQueue rxQueue, IDbContextFactory<AppDbContext> contextFactory, SelectedItemStore selectedItemStore) : base(dialogService, selectedItemStore)
        {
            _taskManager = taskManager;
            _contextFactory = contextFactory;

            LoadFarmListCommand
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(FarmLists.Load);

            LoadSettingCommand
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(settings =>
                {
                    AddFarmInput.SetVillages(LoadVillages(AccountId));
                    AddFarmInput.Set(settings);
                });

            rxQueue.GetObservable<FarmsModified>()
                .Where(x => IsActive && x.AccountId == AccountId)
                .Select(x => x.AccountId)
                .Throttle(TimeSpan.FromMilliseconds(1000), RxSchedulers.TaskpoolScheduler)
                .InvokeCommand(LoadFarmListCommand);

            // The villages of a new account arrive with its first login. What is typed already stays
            rxQueue.GetObservable<VillagesModified>()
                .Where(x => IsActive && x.AccountId == AccountId)
                .Throttle(TimeSpan.FromMilliseconds(500), RxSchedulers.TaskpoolScheduler)
                .Select(x => LoadVillages(x.AccountId))
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(AddFarmInput.RefreshVillages);
        }

        protected override async Task Load(AccountId accountId)
        {
            await LoadFarmListCommand.Execute(accountId);
            await LoadSettingCommand.Execute(accountId);
        }

        [ReactiveCommand(RunInBackground = true)]
        private async Task UpdateFarmList()
        {
            _taskManager.Add<UpdateFarmListTask.Task>(new(AccountId));
            await _dialogService.SendMessage("Information", "Added update farm list task");
        }

        [ReactiveCommand(RunInBackground = true)]
        private async Task AddFarms()
        {
            if (AddFarmInput.GetError() is { } error)
            {
                await _dialogService.SendMessage("Error", error);
                return;
            }

            SaveSetting(AccountId, AddFarmInput.Get());
            _taskManager.Remove<AddFarmTask.Task>(AccountId);
            _taskManager.Add<AddFarmTask.Task>(new(AccountId));
            await _dialogService.SendMessage("Information", "Added add farm task");
        }

        [ReactiveCommand(RunInBackground = true)]
        private async Task StopAddFarms()
        {
            SaveSetting(AccountId, new() { { AccountSettingEnums.FarmAddRemaining, 0 } });
            _taskManager.Remove<AddFarmTask.Task>(AccountId);
            await LoadSettingCommand.Execute(AccountId);
            await _dialogService.SendMessage("Information", "Removed add farm task");
        }

        private List<Village> LoadVillages(AccountId accountId)
        {
            using var context = _contextFactory.CreateDbContext();
            return [.. context.Villages.AsNoTracking().Where(x => x.AccountId == accountId.Value).OrderBy(x => x.Name)];
        }

        [ReactiveCommand(RunInBackground = true)]
        private Dictionary<AccountSettingEnums, int> LoadSetting(AccountId accountId)
        {
            using var context = _contextFactory.CreateDbContext();
            return context.AccountsSetting
                .Where(x => x.AccountId == accountId.Value)
                .ToDictionary(x => x.Setting, x => x.Value);
        }

        [ReactiveCommand(RunInBackground = true)]
        private List<ListBoxItem> LoadFarmList(AccountId accountId)
        {
            using var context = _contextFactory.CreateDbContext();
            return [.. context.FarmLists
                .Where(x => x.AccountId == accountId.Value)
                .Select(x => new ListBoxItem() { Id = x.Id, Color = SplatColor.Black, Content = x.Name })];
        }

        private void SaveSetting(AccountId accountId, Dictionary<AccountSettingEnums, int> settings)
        {
            using var context = _contextFactory.CreateDbContext();
            foreach (var (name, value) in settings) context.SaveSetting(accountId, name, value);
        }
    }
}
