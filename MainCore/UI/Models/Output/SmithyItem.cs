namespace MainCore.UI.Models.Output
{
    public partial class SmithyItem(TroopEnums troop, int level) : TroopItem(troop)
    {
        /// <summary>Target level, 0 is off.</summary>
        [Reactive]
        private int _level = level;
    }
}
