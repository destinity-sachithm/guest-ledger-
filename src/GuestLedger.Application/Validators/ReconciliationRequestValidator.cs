using FluentValidation;
using GuestLedger.Application.DTOs;

namespace GuestLedger.Application.Validators;

public class ReconciliationRequestValidator : AbstractValidator<ReconciliationRequest>
{
    public ReconciliationRequestValidator()
    {
        RuleFor(x => x.PropertyId)
            .GreaterThan(0)
            .WithMessage("PropertyId must be greater than 0.");

        RuleFor(x => x.DateFrom)
            .NotEmpty()
            .WithMessage("DateFrom is required.");

        RuleFor(x => x.DateTo)
            .NotEmpty()
            .WithMessage("DateTo is required.");

        RuleFor(x => x.DateTo)
            .GreaterThanOrEqualTo(x => x.DateFrom)
            .WithMessage("DateTo must be greater than or equal to DateFrom.");

        RuleFor(x => x)
            .Must(x => (x.DateTo.DayNumber - x.DateFrom.DayNumber) < 10)
            .WithMessage("Date range must be less than 10 days.");
    }
}
