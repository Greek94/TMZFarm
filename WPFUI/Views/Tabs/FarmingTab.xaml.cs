using MainCore.UI.ViewModels.Tabs;

using ReactiveUI;


namespace WPFUI.Views.Tabs
{
    using ReactiveUI.Primitives;

    public class FarmingTabBase : ReactiveUserControl<FarmingViewModel>
    {
    }

    /// <summary>
    /// Interaction logic for FarmingTab.xaml
    /// </summary>
    public partial class FarmingTab : FarmingTabBase
    {
        public FarmingTab()
        {
            InitializeComponent();
            this.WhenActivated(d =>
            {
                this.BindCommand(ViewModel, vm => vm.UpdateFarmListCommand, v => v.Load).DisposeWith(d);
                this.BindCommand(ViewModel, vm => vm.AddFarmsCommand, v => v.AddFarmStart).DisposeWith(d);
                this.BindCommand(ViewModel, vm => vm.StopAddFarmsCommand, v => v.AddFarmStop).DisposeWith(d);
                this.OneWayBind(ViewModel, vm => vm.AddFarmInput.Villages, v => v.AddFarmVillage.ItemsSource).DisposeWith(d);
                this.Bind(ViewModel, vm => vm.AddFarmInput.SelectedVillage, v => v.AddFarmVillage.SelectedItem).DisposeWith(d);
                this.Bind(ViewModel, vm => vm.AddFarmInput.Count, v => v.AddFarmCount.Text).DisposeWith(d);
                this.Bind(ViewModel, vm => vm.AddFarmInput.Rank, v => v.AddFarmRank.Text).DisposeWith(d);
                this.Bind(ViewModel, vm => vm.AddFarmInput.MaxDistance, v => v.AddFarmDistance.Text).DisposeWith(d);
                this.Bind(ViewModel, vm => vm.AddFarmInput.Troop, v => v.AddFarmTroop.Text).DisposeWith(d);
                this.Bind(ViewModel, vm => vm.AddFarmInput.Amount, v => v.AddFarmAmount.Text).DisposeWith(d);

                this.OneWayBind(ViewModel, vm => vm.FarmLists.Items, v => v.FarmlistGrid.ItemsSource).DisposeWith(d);
                this.Bind(ViewModel, vm => vm.FarmLists.SelectedItem, v => v.FarmlistGrid.SelectedItem).DisposeWith(d);


            });
        }
    }
}