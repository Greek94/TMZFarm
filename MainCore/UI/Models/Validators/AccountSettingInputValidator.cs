using FluentValidation;

using MainCore.UI.Models.Input;

namespace MainCore.UI.Models.Validators
{
    public class AccountSettingInputValidator : AbstractValidator<AccountSettingInput>
    {
        public AccountSettingInputValidator()
        {
            RuleFor(x => x.TransferInterval.Min)
                .LessThanOrEqualTo(x => x.TransferInterval.Max)
                .WithMessage("Minimum send resources interval ({PropertyValue}) should be less than maximum ({ComparisonValue})");
            RuleFor(x => x.TransferInterval.Min)
                .GreaterThanOrEqualTo(10)
                .WithMessage("Minimum send resources interval ({PropertyValue}) should be at least 10 minutes");
            RuleFor(x => x.TransferBalanceThreshold.Value)
                .InclusiveBetween(5, 90)
                .WithMessage("Balance difference ({PropertyValue}) should be from 5 to 90");

            RuleFor(x => x.ClickDelay.Min)
                .LessThanOrEqualTo(x => x.ClickDelay.Max)
                .WithMessage("Minimum click delay ({PropertyValue}) should be less than maximum click delay ({ComparisonValue})");
            RuleFor(x => x.ClickDelay.Min)
                .GreaterThanOrEqualTo(0)
                .WithMessage("Minimum click delay ({PropertyValue}) should be positive number");
            RuleFor(x => x.TaskDelay.Min)
                .LessThanOrEqualTo(x => x.TaskDelay.Max)
                .WithMessage("Minimum task delay ({PropertyValue}) should be less than maximum task delay ({ComparisonValue})");
            RuleFor(x => x.TaskDelay.Min)
                .GreaterThanOrEqualTo(0)
                .WithMessage("Minimum task delay ({PropertyValue}) should be positive number");

            RuleFor(x => x.FarmInterval.Min)
                .LessThanOrEqualTo(x => x.FarmInterval.Max)
                .WithMessage("Minimum farm interval ({PropertyValue}) should be less than maximum farm interval ({ComparisonValue})");
            RuleFor(x => x.FarmInterval.Min)
                .GreaterThanOrEqualTo(0)
                .WithMessage("Minimum farm interval ({PropertyValue}) should be positive number");

            RuleFor(x => x.FarmMinBounty.Value)
                .InclusiveBetween(0, 100000)
                .WithMessage("Farm bounty ({PropertyValue}) should be from 0 to 100000");
            RuleFor(x => x.FarmRestHours.Value)
                .InclusiveBetween(1, 168)
                .WithMessage("Farm rest time ({PropertyValue}) should be from 1 to 168 hours");

            RuleFor(x => x.AttackCheckInterval.Min)
                .LessThanOrEqualTo(x => x.AttackCheckInterval.Max)
                .WithMessage("Minimum attack check interval ({PropertyValue}) should be less than maximum attack check interval ({ComparisonValue})");
            RuleFor(x => x.AttackCheckInterval.Min)
                .GreaterThanOrEqualTo(1)
                .WithMessage("Minimum attack check interval ({PropertyValue}) should be at least 1 minute");
        }
    }
}