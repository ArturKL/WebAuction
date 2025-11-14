using FluentValidation;
using Auction.Models;

namespace Auction.Validation;

public class ListingUpdateValidationRules : AbstractValidator<ListingUpdate>
{
    public ListingUpdateValidationRules()
    {
        RuleFor(x => x.Title)
            .Length(3, 200)
            .When(x => !string.IsNullOrWhiteSpace(x.Title))
            .WithMessage("Title must be between 3 and 200 characters");
        
        RuleFor(x => x.Description)
            .MinimumLength(10)
            .When(x => !string.IsNullOrWhiteSpace(x.Description))
            .WithMessage("Description must be at least 10 characters");
        
        RuleFor(x => x.EndTime)
            .Must(endTime => endTime == null || endTime > DateTime.UtcNow)
            .WithMessage("End time must be in the future");
        
        RuleFor(x => x.BuyNowPrice)
            .GreaterThan(0)
            .When(x => x.BuyNowPrice.HasValue)
            .WithMessage("Buy now price must be greater than 0");
    }
}

