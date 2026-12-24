using FluentValidation;

using MainCore.UI.Models.Input;

namespace MainCore.UI.Models.Validators
{
    public class VillageSettingInputValidator : AbstractValidator<VillageSettingInput>
    {
        public VillageSettingInputValidator()
        {
            RuleFor(x => x.TransferRole)
                .Must(x => Enum.IsDefined((TransferRoleEnums)x))
                .WithMessage("Send resources role is not valid");
            RuleFor(x => x.Celebration)
                .Must(x => Enum.IsDefined((CelebrationEnums)x))
                .WithMessage("Celebration is not valid");
            RuleFor(x => x.SmithyLevels)
                .Must(x => x.Get().All(level => level is >= 0 and <= 20))
                .WithMessage("Smithy levels should be from 0 to 20");
            RuleFor(x => x.SettleMode)
                .Must(x => Enum.IsDefined((SettleModeEnums)x))
                .WithMessage("Founding mode is not valid");
            RuleFor(x => x.SettleValley)
                .Must(x => Enum.IsDefined((ValleyEnums)x))
                .WithMessage("Valley type is not valid");
            RuleFor(x => x.SettleDistance.Value)
                .InclusiveBetween(1, 30)
                .WithMessage("Distance to found a village should be from 1 to 30");
            RuleFor(x => x.Demolish)
                .Must(x => Enum.IsDefined((DemolishModeEnums)x.Mode))
                .WithMessage("Demolish mode is not valid");
            RuleFor(x => x.Demolish)
                .Must(x => x.Mode == 0 || x.GetBuilding().Location != 0)
                .WithMessage("Choose the building to demolish");
            RuleFor(x => x.Demolish)
                .Must(x => x.Level is >= 0 and <= 19)
                .WithMessage("Demolish target level should be from 0 to 19");
            RuleFor(x => x.TransferKeepWarehouse.Value).InclusiveBetween(0, 100).WithMessage("Keep warehouse ({PropertyValue}) should be from 0 to 100");
            RuleFor(x => x.TransferKeepGranary.Value).InclusiveBetween(0, 100).WithMessage("Keep granary ({PropertyValue}) should be from 0 to 100");
            RuleFor(x => x.TransferFillWarehouse.Value).InclusiveBetween(0, 100).WithMessage("Fill warehouse ({PropertyValue}) should be from 0 to 100");
            RuleFor(x => x.TransferFillGranary.Value).InclusiveBetween(0, 100).WithMessage("Fill granary ({PropertyValue}) should be from 0 to 100");

            RuleFor(x => x.TrainTroopRepeatTime.Min)
                .LessThanOrEqualTo(x => x.TrainTroopRepeatTime.Max)
                .WithMessage("Minimum next train troop ({PropertyValue}) should be less than maximum next train troop ({ComparisonValue})");
            RuleFor(x => x.TrainTroopRepeatTime.Min)
                .GreaterThanOrEqualTo(0)
                .WithMessage("Minimum next train troop ({PropertyValue}) should be positive number");

            RuleFor(x => x.BarrackAmount.Min)
                .LessThanOrEqualTo(x => x.BarrackAmount.Max)
                .WithMessage("Minimum barrack amount troop ({PropertyValue}) should be less than maximum barrack amount troop ({ComparisonValue})");
            RuleFor(x => x.BarrackAmount.Min)
                .GreaterThanOrEqualTo(0)
                .WithMessage("Minimum barrack amount troop ({PropertyValue}) should be positive number");

            RuleFor(x => x.StableAmount.Min)
                .LessThanOrEqualTo(x => x.StableAmount.Max)
                .WithMessage("Minimum stable amount troop ({PropertyValue}) should be less than maximum stable amount troop ({ComparisonValue})");
            RuleFor(x => x.StableAmount.Min)
                .GreaterThanOrEqualTo(0)
                .WithMessage("Minimum stable amount troop ({PropertyValue}) should be positive number");

            RuleFor(x => x.GreatBarrackAmount.Min)
                .LessThanOrEqualTo(x => x.GreatBarrackAmount.Max)
                .WithMessage("Minimum greatbarrack amount troop ({PropertyValue}) should be less than maximum greatbarrack amount troop ({ComparisonValue})");
            RuleFor(x => x.GreatBarrackAmount.Min)
                .GreaterThanOrEqualTo(0)
                .WithMessage("Minimum greatbarrack amount troop ({PropertyValue}) should be positive number");

            RuleFor(x => x.GreatStableAmount.Min)
                .LessThanOrEqualTo(x => x.GreatStableAmount.Max)
                .WithMessage("Minimum greatstable amount troop ({PropertyValue}) should be less than maximum greatstable amount troop ({ComparisonValue})");
            RuleFor(x => x.GreatStableAmount.Min)
                .GreaterThanOrEqualTo(0)
                .WithMessage("Minimum greatstable amount troop ({PropertyValue}) should be positive number");

            RuleFor(x => x.WorkshopAmount.Min)
                .LessThanOrEqualTo(x => x.WorkshopAmount.Max)
                .WithMessage("Minimum workshop amount troop ({PropertyValue}) should be less than maximum workshop amount troop ({ComparisonValue})");
            RuleFor(x => x.WorkshopAmount.Min)
                .GreaterThanOrEqualTo(0)
                .WithMessage("Minimum workshop amount troop ({PropertyValue}) should be positive number");
        }
    }
}