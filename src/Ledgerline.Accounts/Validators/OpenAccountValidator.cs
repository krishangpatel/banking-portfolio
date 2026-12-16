using FluentValidation;
using Ledgerline.Accounts.Dtos;

namespace Ledgerline.Accounts.Validators;

public sealed class OpenAccountValidator : AbstractValidator<OpenAccountRequest>
{
    private const int MinimumAge = 18;

    private readonly TimeProvider _clock;

    public OpenAccountValidator(TimeProvider clock)
    {
        _clock = clock;

        // 200 matches the FullName column in AccountsDbContext.
        RuleFor(c => c.FullName)
            .NotEmpty().WithMessage("Full name is required.")
            .MaximumLength(200).WithMessage("Full name can't be longer than 200 characters.");

        // Stop: if the date is missing, don't also report "must be 18".
        RuleFor(c => c.DateOfBirth)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Date of birth is required.")
            .Must(BeOldEnough).WithMessage($"You must be at least {MinimumAge} years old.");

        // [0-9], not \d: in .NET, \d also matches digits from other alphabets.
        RuleFor(c => c.SsnLast4)
            .NotNull().WithMessage("SSN last 4 is required.")
            .Matches(@"^[0-9]{4}\z").WithMessage("SSN last 4 must be exactly 4 digits.");

        // The column is decimal(18,2): SQL Server would silently round $10.005.
        RuleFor(c => c.InitialDeposit)
            .NotNull().WithMessage("Initial deposit is required.")
            .GreaterThanOrEqualTo(0).WithMessage("Initial deposit can't be negative.")
            .PrecisionScale(18, 2, ignoreTrailingZeros: true)
            .WithMessage("Initial deposit can't have more than 2 decimal places.");
    }

    private bool BeOldEnough(DateOnly? dateOfBirth)
    {
        var today = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
        return dateOfBirth <= today.AddYears(-MinimumAge);
    }
}
