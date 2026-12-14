using Bank.Api.Domain;
using Xunit;

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("Savings@2026ab")]
    [InlineData("Fixed-Deposit-9")]
    [InlineData("aB3$aB3$aB3$")]                // exactly 12 characters
    public void Strong_passwords_are_accepted(string password)
        => Assert.True(PasswordPolicy.IsValid(password));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Sh0rt!pass")]                  // fewer than 12 characters
    [InlineData("savings@2026ab")]              // no uppercase letter
    [InlineData("SAVINGS@2026AB")]              // no lowercase letter
    [InlineData("Savings@Portal")]              // no number
    [InlineData("Savings2026abc")]              // no special character
    public void Weak_passwords_are_rejected(string? password)
        => Assert.False(PasswordPolicy.IsValid(password));

    [Fact]
    public void Passwords_longer_than_256_characters_are_rejected()
        => Assert.False(PasswordPolicy.IsValid("Aa1!" + new string('x', 253)));
}
