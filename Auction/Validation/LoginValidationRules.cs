using FluentValidation;
using Auction.Models;

namespace Auction.Validation;

public class LoginValidationRules : AbstractValidator<LoginRequest>
{
    public LoginValidationRules()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .WithMessage("Email is required")
            .Matches(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")
            .WithMessage("Invalid email format");
        
        RuleFor(x => x.Password)
            .NotEmpty()
            .WithMessage("Password is required")
            .MinimumLength(1)
            .WithMessage("Password cannot be empty");
    }
}

