using FluentValidation;
using Auction.Models;

namespace Auction.Validation;

public class DepositValidationRules : AbstractValidator<DepositDto>
{
    public DepositValidationRules()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage("Deposit amount must be greater than 0");
        
        RuleFor(x => x.Note)
            .MaximumLength(500)
            .When(x => !string.IsNullOrWhiteSpace(x.Note))
            .WithMessage("Note must be less than 500 characters");
    }
}

