namespace Bank.Api.Domain;
public class Customer {
    public int Id {get;set;}
    public string Name {get;set;} = "";
    public string Email {get;set;} = "";
    public string PasswordHash {get;set;} = "";
    public string Role {get;set;} = "Customer";
    public SavingsAccount? Account {get;set;}
}
public class SavingsAccount {
    public int Id {get;set;}
    public int CustomerId {get;set;}
    public Customer Customer {get;set;} = null!;
    public decimal Balance {get;set;}
    public byte[] Version {get;set;} = [];
}
public class BankTransaction {
    public long Id {get;set;}
    public int AccountId {get;set;}
    public SavingsAccount Account {get;set;} = null!;
    public string Type {get;set;} = "";
    public decimal Amount {get;set;}
    public decimal BalanceAfter {get;set;}
    public DateTimeOffset CreatedAt {get;set;}
    public int? FixedDepositId {get;set;}
    public FixedDeposit? FixedDeposit {get;set;}
}
public class FixedDeposit {
    public int Id {get;set;}
    public int AccountId {get;set;}
    public SavingsAccount Account {get;set;} = null!;
    public decimal Principal {get;set;}
    public int TenureMonths {get;set;}
    public decimal AnnualRate {get;set;}
    public DateOnly OpenedOn {get;set;}
    public DateOnly MaturesOn {get;set;}
    public decimal AccruedInterest {get;set;}
    public decimal? Payout {get;set;}
    public DateOnly? ClosedOn {get;set;}
    public string Status {get;set;} = "Active";
    public byte[] Version {get;set;} = [];
}
public static class Interest {
    private static readonly IReadOnlyDictionary<int,decimal> Rates = new Dictionary<int,decimal>{{3,4m},{6,5m},{12,6m},{24,6.5m}};
    public static IEnumerable<FdOffer> Offers() => Rates.OrderBy(x=>x.Key).Select(x=>new FdOffer(x.Key,x.Value));
    public static decimal Rate(int months) => Rates.TryGetValue(months,out var rate) ? rate : throw new ArgumentException("Choose 3, 6, 12 or 24 months.");
    public static decimal Money(decimal value) => decimal.Round(value,2,MidpointRounding.AwayFromZero);
    public static decimal Calculate(decimal principal, decimal annualRate, DateOnly start, DateOnly end) => Money(principal * annualRate / 100m * Math.Max(0,end.DayNumber-start.DayNumber) / 365m);
    public static decimal Earned(FixedDeposit fd, DateOnly asOf, bool premature=false) => Calculate(fd.Principal, premature ? Math.Max(0m,fd.AnnualRate-1m) : fd.AnnualRate, fd.OpenedOn, asOf < fd.MaturesOn ? asOf : fd.MaturesOn);
    public static decimal MaturityValue(FixedDeposit fd) => fd.Principal + Earned(fd,fd.MaturesOn);
}

public record FdOffer(int TenureMonths, decimal AnnualRate);
