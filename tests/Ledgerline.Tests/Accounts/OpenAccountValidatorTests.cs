using FluentValidation.TestHelper;
using Ledgerline.Accounts.Dtos;
using Ledgerline.Accounts.Validators;
using Microsoft.Extensions.Time.Testing;

namespace Ledgerline.Tests.Accounts;

public sealed class OpenAccountValidatorTests
{
    // A fixed clock, so the birthday cases give the same answer every day.
    private static readonly FakeTimeProvider Clock =
        new(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));

    private static readonly OpenAccountRequest Valid =
        new("Ada Lovelace", new DateOnly(1990, 5, 1), "1234", 100.50m);

    private readonly OpenAccountValidator _validator = new(Clock);

    [Fact]
    public void Accepts_a_valid_request() =>
        _validator.TestValidate(Valid).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_a_missing_name(string? name) =>
        _validator.TestValidate(Valid with { FullName = name })
            .ShouldHaveValidationErrorFor(c => c.FullName);

    [Fact]
    public void Limits_the_name_to_the_column_length()
    {
        _validator.TestValidate(Valid with { FullName = new string('a', 200) })
            .ShouldNotHaveAnyValidationErrors();
        _validator.TestValidate(Valid with { FullName = new string('a', 201) })
            .ShouldHaveValidationErrorFor(c => c.FullName);
    }

    [Fact]
    public void Accepts_someone_turning_18_today() =>
        _validator.TestValidate(Valid with { DateOfBirth = new DateOnly(2008, 12, 9) })
            .ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Rejects_someone_turning_18_tomorrow() =>
        _validator.TestValidate(Valid with { DateOfBirth = new DateOnly(2008, 12, 10) })
            .ShouldHaveValidationErrorFor(c => c.DateOfBirth);

    [Fact]
    public void Reports_only_one_error_for_a_missing_birth_date()
    {
        var result = _validator.TestValidate(Valid with { DateOfBirth = null });

        var error = Assert.Single(result.Errors);
        Assert.Equal("Date of birth is required.", error.ErrorMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("12345")]
    [InlineData("12a4")]
    [InlineData("1234\n")]
    [InlineData("١٢٣٤")] // Arabic-Indic digits, which \d would accept
    public void Rejects_a_bad_ssn_last_4(string? ssnLast4) =>
        _validator.TestValidate(Valid with { SsnLast4 = ssnLast4 })
            .ShouldHaveValidationErrorFor(c => c.SsnLast4);

    // Strings, because C# doesn't allow decimal values in attributes.
    [Theory]
    [InlineData("0")] // FR-1.1 allows a $0 opening deposit
    [InlineData("0.01")]
    [InlineData("10.500")]
    public void Accepts_a_valid_deposit(string deposit) =>
        _validator.TestValidate(Valid with { InitialDeposit = Dollars(deposit) })
            .ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("-0.01")]
    [InlineData("10.005")]
    public void Rejects_a_bad_deposit(string deposit) =>
        _validator.TestValidate(Valid with { InitialDeposit = Dollars(deposit) })
            .ShouldHaveValidationErrorFor(c => c.InitialDeposit);

    [Fact]
    public void Rejects_a_missing_deposit() =>
        _validator.TestValidate(Valid with { InitialDeposit = null })
            .ShouldHaveValidationErrorFor(c => c.InitialDeposit);

    private static decimal Dollars(string amount) =>
        decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);
}
