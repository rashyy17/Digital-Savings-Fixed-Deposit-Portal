using Bank.Api.Domain;
using Bank.Api.Services;
using Xunit;
public class InterestTests
{
    private static FixedDeposit Sample() => new() { Principal = 10000m, AnnualRate = 6m, OpenedOn = new(2026, 1, 1), MaturesOn = new(2027, 1, 1), TenureMonths = 12 };
    [Fact] public void AnnualMaturity() => Assert.Equal(10600m, Interest.MaturityValue(Sample()));
    [Fact] public void AccrualUsesElapsedDays() => Assert.Equal(49.32m, Interest.Earned(Sample(), new(2026, 1, 31)));
    [Fact] public void EarlyClosureReducesRate() => Assert.Equal(41.10m, Interest.Earned(Sample(), new(2026, 1, 31), true));
    [Fact] public void NoInterestOnOpeningDay() => Assert.Equal(0m, Interest.Earned(Sample(), new(2026, 1, 1)));
    [Fact] public void AccrualStopsAtMaturity() => Assert.Equal(600m, Interest.Earned(Sample(), new(2027, 2, 1)));
    [Fact] public void LeapYearUsesActual365() => Assert.Equal(601.64m, Interest.Calculate(10000m, 6m, new(2024, 1, 1), new(2025, 1, 1)));
    [Fact] public void MonthEndDateClamps() => Assert.Equal(new DateOnly(2026, 4, 30), new DateOnly(2026, 1, 31).AddMonths(3));
    [Theory][InlineData(0)][InlineData(-1)][InlineData(1.001)][InlineData(100000001)] public void InvalidAmounts(double amount) => Assert.Throws<ArgumentException>(() => BankService.ValidateAmount((decimal)amount));
    [Fact] public void UnsupportedTenure() => Assert.Throws<ArgumentException>(() => Interest.Rate(5));
    [Fact]
    public void OffersMatchServerRates()
    {
        var offers = Interest.Offers().ToArray();
        Assert.Equal(new[] { 3, 6, 12, 24 }, offers.Select(o => o.TenureMonths).ToArray());
        Assert.All(offers, o => Assert.Equal(o.AnnualRate, Interest.Rate(o.TenureMonths)));
    }
    [Fact] public void ValidAmount() => BankService.ValidateAmount(100.01m);
}
