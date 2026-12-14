namespace Bank.Api.Domain;

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "Customer";   // "Customer" or "Admin"
    public SavingsAccount? Account { get; set; }      // null for the admin
}

public class SavingsAccount
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public decimal Balance { get; set; }
    public byte[] Version { get; set; } = [];         // SQL Server rowversion (optimistic concurrency)
}

public class BankTransaction
{
    public long Id { get; set; }
    public int AccountId { get; set; }
    public SavingsAccount Account { get; set; } = null!;
    public string Type { get; set; } = "";            // Deposit, Withdrawal, FD Open, FD Early Close, FD Maturity
    public decimal Amount { get; set; }               // signed: + credit, - debit
    public decimal BalanceAfter { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public int? FixedDepositId { get; set; }          // only set for FD-related transactions
    public FixedDeposit? FixedDeposit { get; set; }
}

public class FixedDeposit
{
    public int Id { get; set; }
    public int AccountId { get; set; }
    public SavingsAccount Account { get; set; } = null!;
    public decimal Principal { get; set; }
    public int TenureMonths { get; set; }
    public decimal AnnualRate { get; set; }           // percent, fixed when the FD is opened
    public DateOnly OpenedOn { get; set; }
    public DateOnly MaturesOn { get; set; }
    public decimal AccruedInterest { get; set; }
    public decimal? Payout { get; set; }
    public DateOnly? ClosedOn { get; set; }
    public string Status { get; set; } = "Active";    // Active, Matured or Withdrawn
    public byte[] Version { get; set; } = [];         // SQL Server rowversion (optimistic concurrency)
}

/// <summary>FD rates and interest maths: simple interest, actual days / 365, rounded to paise.</summary>
public static class Interest
{
    private static readonly IReadOnlyDictionary<int, decimal> Rates = new Dictionary<int, decimal>
    {
        { 3, 4m },
        { 6, 5m },
        { 12, 6m },
        { 24, 6.5m },
    };

    public static IEnumerable<FdOffer> Offers()
        => Rates.OrderBy(x => x.Key).Select(x => new FdOffer(x.Key, x.Value));

    public static decimal Rate(int months)
        => Rates.TryGetValue(months, out var rate)
            ? rate
            : throw new ArgumentException("Choose 3, 6, 12 or 24 months.");

    public static decimal Money(decimal value)
        => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>Principal × rate / 100 × days / 365.</summary>
    public static decimal Calculate(decimal principal, decimal annualRate, DateOnly start, DateOnly end)
    {
        var days = Math.Max(0, end.DayNumber - start.DayNumber);
        return Money(principal * annualRate / 100m * days / 365m);
    }

    /// <summary>
    /// Interest earned up to asOf (never past maturity).
    /// Premature closure uses the annual rate minus one percentage point, floored at zero.
    /// </summary>
    public static decimal Earned(FixedDeposit fd, DateOnly asOf, bool premature = false)
    {
        var rate = premature ? Math.Max(0m, fd.AnnualRate - 1m) : fd.AnnualRate;
        var end = asOf < fd.MaturesOn ? asOf : fd.MaturesOn;
        return Calculate(fd.Principal, rate, fd.OpenedOn, end);
    }

    public static decimal MaturityValue(FixedDeposit fd)
        => fd.Principal + Earned(fd, fd.MaturesOn);
}

public record FdOffer(int TenureMonths, decimal AnnualRate);
