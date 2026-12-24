using System.Collections.ObjectModel;

using MainCore.UI.Models.Output;
using MainCore.UI.ViewModels.Abstract;

namespace MainCore.UI.ViewModels.UserControls
{
    /// <summary>One target level for each of the eight troops of the tribe.</summary>
    public class SmithyInputViewModel : ViewModelBase
    {
        public const int TroopCount = 8;

        private int[] _levels = new int[TroopCount];

        public ObservableCollection<SmithyItem> Items { get; } = [];

        /// <summary>Keeps the stored levels while the tribe is not known yet.</summary>
        public int[] Get() => Items.Count == TroopCount ? [.. Items.Select(x => x.Level)] : _levels;

        public void Set(int[] levels, TribeEnums tribe)
        {
            _levels = levels;
            Items.Clear();
            foreach (var (index, troop) in tribe.GetSmithyTroops().Index()) Items.Add(new(troop, levels[index]));
        }

        public void ChangeTribe(TribeEnums tribe) => Set(Get(), tribe);
    }
}
