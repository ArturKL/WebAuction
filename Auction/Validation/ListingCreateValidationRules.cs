using FluentValidation;
using Auction.Models;

namespace Auction.Validation;

public class ListingCreateValidationRules : AbstractValidator<ListingCreateDto>
{
    public ListingCreateValidationRules()
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .WithMessage("Title is required")
            .Length(3, 200)
            .WithMessage("Title must be between 3 and 200 characters");
        
        RuleFor(x => x.Description)
            .NotEmpty()
            .WithMessage("Description is required")
            .MinimumLength(10)
            .WithMessage("Description must be at least 10 characters");
        
        RuleFor(x => x.StartingPrice)
            .GreaterThan(0)
            .WithMessage("Starting price must be greater than 0");
        
        RuleFor(x => x.EndTime)
            .NotEmpty()
            .WithMessage("End time is required")
            .Must(endTime => endTime > DateTime.UtcNow)
            .WithMessage("End time must be in the future");
    }
}

