using FluentValidation;
using Auction.Models;

namespace Auction.Validation;

public class SignupValidationRules : AbstractValidator<SignupRequest>
{
    public SignupValidationRules()
    {
        RuleFor(user => user.Name)
            .Length(1, 100)
            .WithMessage("Name must be between 1 and 100 characters");
        RuleFor(user => user.Email)
            .Matches(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")
            .WithMessage("Invalid Email");
        RuleFor(user => user.Password)
            .Matches(@"^(?=.*\d).{8,}$")
            .WithMessage("Password must be at least 8 characters and contain at least one digit");
    }
}

