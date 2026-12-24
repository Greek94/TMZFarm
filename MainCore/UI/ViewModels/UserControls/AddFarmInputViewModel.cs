using System.Collections.ObjectModel;

using MainCore.Features.AddFarm;
using MainCore.UI.Models.Output;
using MainCore.UI.ViewModels.Abstract;

namespace MainCore.UI.ViewModels.UserControls
{
    /// <summary>What to add to the farm lists, and from where in the statistics.</summary>
    public partial class AddFarmInputViewModel : ViewModelBase
    {
        public ObservableCollection<ComboBoxItem<int>> Villages { get; } = [new(0, "Choose a village")];

        [Reactive]
        private ComboBoxItem<int>? _selectedVillage;

        public ObservableCollection<ComboBoxItem<FarmSourceEnums>> Sources { get; } =
        [
            new(FarmSourceEnums.Statistics, "Statistics (smallest players first)"),
            new(FarmSourceEnums.Map, "Map (nearest villages first)"),
        ];

        [Reactive]
        private ComboBoxItem<FarmSourceEnums>? _selectedSource;

        [Reactive]
        private int _minPopulation;

        [Reactive]
        private int _maxPopulation;

        [Reactive]
        private bool _noAllianceOnly;

        [Reactive]
        private int _count;

        [Reactive]
        private int _rank;

        [Reactive]
        private int _maxDistance;

        [Reactive]
        private int _troop;

        [Reactive]
        private int _amount;

        public void SetVillages(List<Village> villages)
        {
            while (Villages.Count > 1) Villages.RemoveAt(1);
            foreach (var village in villages) Villages.Add(new(village.Id, village.Name));
        }

        /// <summary>Keeps the chosen village when it is still there.</summary>
        public void RefreshVillages(List<Village> villages)
        {
            var chosen = SelectedVillage?.Content ?? 0;
            SetVillages(villages);
            SelectedVillage = Villages.FirstOrDefault(x => x.Content == chosen) ?? Villages[0];
        }

        public void Set(Dictionary<AccountSettingEnums, int> settings)
        {
            int Read(AccountSettingEnums name) => settings.GetValueOrDefault(name, AppDbContext.AccountDefaultSettings[name]);
            SelectedVillage = Villages.FirstOrDefault(x => x.Content == Read(AccountSettingEnums.FarmAddVillage)) ?? Villages[0];
            SelectedSource = Sources.FirstOrDefault(x => (int)x.Content == Read(AccountSettingEnums.FarmAddSource)) ?? Sources[0];
            MinPopulation = Read(AccountSettingEnums.FarmAddMinPopulation);
            MaxPopulation = Read(AccountSettingEnums.FarmAddMaxPopulation);
            NoAllianceOnly = Read(AccountSettingEnums.FarmMapNoAlliance) == 1;
            Count = Read(AccountSettingEnums.FarmAddRemaining);
            Rank = Read(AccountSettingEnums.FarmAddRank);
            MaxDistance = Read(AccountSettingEnums.FarmAddMaxDistance);
            Troop = Read(AccountSettingEnums.FarmAddTroop);
            Amount = Read(AccountSettingEnums.FarmAddAmount);
        }

        private bool IsMap => SelectedSource?.Content == FarmSourceEnums.Map;

        /// <summary>Null when everything can be used.</summary>
        public string? GetError()
        {
            if (SelectedVillage is null or { Content: 0 }) return "Choose the village that sends the troops";
            if (Count is < 1 or > 10_000) return "Villages to add should be from 1 to 10000";
            if (Rank < 0) return "Start rank should be 0 (last page) or a rank";
            if (MaxDistance < 0) return "Maximum distance should be 0 (no limit) or more";
            if (IsMap && MaxDistance is < 1 or > AddFarmTask.MaxRadius) return $"Maximum distance for the map should be from 1 to {AddFarmTask.MaxRadius}";
            if (MinPopulation < 0 || MaxPopulation < 0 || (MaxPopulation > 0 && MinPopulation > MaxPopulation)) return "Population should be a range such as 0 to 300 (maximum 0 = no limit)";
            if (Troop is < 1 or > 10) return "Troop number should be from 1 to 10";
            return Amount < 1 ? "Troops for each target should be at least 1" : null;
        }

        public Dictionary<AccountSettingEnums, int> Get() => new()
        {
            { AccountSettingEnums.FarmAddVillage, SelectedVillage?.Content ?? 0 },
            { AccountSettingEnums.FarmAddRemaining, Count },
            { AccountSettingEnums.FarmAddRank, Rank },
            { AccountSettingEnums.FarmAddSource, (int)(SelectedSource?.Content ?? FarmSourceEnums.Statistics) },
            { AccountSettingEnums.FarmAddMinPopulation, MinPopulation },
            { AccountSettingEnums.FarmAddMaxPopulation, MaxPopulation },
            { AccountSettingEnums.FarmMapNoAlliance, NoAllianceOnly ? 1 : 0 },
            { AccountSettingEnums.FarmAddMaxDistance, MaxDistance },
            { AccountSettingEnums.FarmAddTroop, Troop },
            { AccountSettingEnums.FarmAddAmount, Amount },
        };
    }
}
