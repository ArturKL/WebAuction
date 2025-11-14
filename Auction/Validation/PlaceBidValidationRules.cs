using FluentValidation;
using Auction.Models;

namespace Auction.Validation;

public class PlaceBidValidationRules : AbstractValidator<PlaceBidRequest>
{
    public PlaceBidValidationRules()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage("Bid amount must be greater than 0");
    }
}

