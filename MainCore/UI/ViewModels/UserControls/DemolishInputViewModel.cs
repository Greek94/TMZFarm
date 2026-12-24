using System.Collections.ObjectModel;

using MainCore.UI.Models.Output;
using MainCore.UI.ViewModels.Abstract;

namespace MainCore.UI.ViewModels.UserControls
{
    /// <summary>Chooses one building of the village that can be demolished.</summary>
    public partial class DemolishInputViewModel : ViewModelBase
    {
        public static readonly VillageSettingEnums[] Settings =
        [
            VillageSettingEnums.DemolishMode,
            VillageSettingEnums.DemolishLocation,
            VillageSettingEnums.DemolishType,
            VillageSettingEnums.DemolishLevel,
        ];

        private const int FirstSlot = 19;
        private const int WallSlot = 40;

        // The list clears the selection while it is rebuilt, so the stored choice is kept apart
        private (int Location, BuildingEnums Type) _stored;

        public ObservableCollection<ComboBoxItem<(int Location, BuildingEnums Type)>> Buildings { get; } = [new((0, BuildingEnums.Site), "Choose a building")];

        [Reactive]
        private ComboBoxItem<(int Location, BuildingEnums Type)>? _selectedBuilding;

        /// <summary>The number of a <see cref="DemolishModeEnums"/>, same order as the list on the screen.</summary>
        [Reactive]
        private int _mode;

        [Reactive]
        private int _level;

        public void SetBuildings(List<Building> buildings)
        {
            while (Buildings.Count > 1) Buildings.RemoveAt(1);
            foreach (var building in buildings)
            {
                if (building.Location is < FirstSlot or >= WallSlot || building.Type == BuildingEnums.Site || building.Level < 1) continue;
                Buildings.Add(new((building.Location, building.Type), $"[{building.Location}] {building.Type.Humanize()} | lvl {building.Level}"));
            }
            Select();
        }

        public void Set(int mode, int location, BuildingEnums type, int level)
        {
            Mode = mode;
            Level = level;
            _stored = (location, type);
            Select();
        }

        /// <summary>Slot 0 when nothing is chosen or the chosen building is gone.</summary>
        public (int Location, BuildingEnums Type) GetBuilding() => SelectedBuilding?.Content ?? (0, BuildingEnums.Site);

        private void Select() => SelectedBuilding = Buildings.FirstOrDefault(x => x.Content == _stored) ?? Buildings[0];
    }
}
