using Bank.Api.Data;
using Bank.Api.Domain;
using Bank.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Xunit;

/// <summary>
/// Tests BankService against EF Core's in-memory database and a fake clock.
/// The in-memory provider does not enforce SQL Server rowversion or check constraints,
/// so concurrency is covered by the acceptance script, not here.
/// </summary>
public class BankServiceTests
{
    private readonly string dbName = Guid.NewGuid().ToString();
    private readonly FakeTimeProvider clock = new(new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero));
    private readonly BankService service;

    public BankServiceTests()
    {
        service = new BankService(NewDb(), clock);
    }

    /// <summary>A fresh context on the same in-memory database, so assertions read what was saved.</summary>
    private BankDb NewDb() => new(new DbContextOptionsBuilder<BankDb>().UseInMemoryDatabase(dbName).Options);

    private int AddCustomer(decimal balance, string email = "test@example.com")
    {
        using var db = NewDb();
        var customer = new Customer
        {
            Name = "Test Customer",
            Email = email,
            Account = new SavingsAccount { Balance = balance },
        };
        db.Customers.Add(customer);
        db.SaveChanges();
        return customer.Id;
    }

    private SavingsAccount AccountOf(int customerId)
    {
        using var db = NewDb();
        return db.Accounts.Single(a => a.CustomerId == customerId);
    }

    private List<BankTransaction> TransactionsOf(int customerId)
    {
        using var db = NewDb();
        return db.Transactions.Where(t => t.Account.CustomerId == customerId).OrderBy(t => t.Id).ToList();
    }

    private FixedDeposit OnlyFdOf(int customerId)
    {
        using var db = NewDb();
        return db.FixedDeposits.Single(f => f.Account.CustomerId == customerId);
    }

    [Fact]
    public async Task Deposit_and_withdrawal_update_balance_and_log_signed_transactions()
    {
        var id = AddCustomer(balance: 0m);

        await service.ChangeBalance(id, 5000m, deposit: true);
        await service.ChangeBalance(id, 1200m, deposit: false);

        Assert.Equal(3800m, AccountOf(id).Balance);
        var tx = TransactionsOf(id);
        Assert.Equal(new[] { "Deposit", "Withdrawal" }, tx.Select(t => t.Type));
        Assert.Equal(new[] { 5000m, -1200m }, tx.Select(t => t.Amount));
        Assert.Equal(new[] { 5000m, 3800m }, tx.Select(t => t.BalanceAfter));
    }

    [Fact]
    public async Task Withdrawal_above_balance_is_rejected_and_nothing_is_saved()
    {
        var id = AddCustomer(balance: 1000m);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.ChangeBalance(id, 1500m, deposit: false));

        Assert.Equal("Insufficient savings balance.", error.Message);
        Assert.Equal(1000m, AccountOf(id).Balance);
        Assert.Empty(TransactionsOf(id));
    }

    [Fact]
    public async Task Opening_an_fd_moves_money_from_savings_at_the_bank_rate()
    {
        var id = AddCustomer(balance: 20000m);

        await service.Open(id, 10000m, months: 12);

        Assert.Equal(10000m, AccountOf(id).Balance);

        var fd = OnlyFdOf(id);
        Assert.Equal(10000m, fd.Principal);
        Assert.Equal(6m, fd.AnnualRate);
        Assert.Equal(new DateOnly(2026, 1, 1), fd.OpenedOn);
        Assert.Equal(new DateOnly(2027, 1, 1), fd.MaturesOn);
        Assert.Equal("Active", fd.Status);

        var tx = Assert.Single(TransactionsOf(id));
        Assert.Equal("FD Open", tx.Type);
        Assert.Equal(-10000m, tx.Amount);
        Assert.Equal(fd.Id, tx.FixedDepositId);
    }

    [Fact]
    public async Task Opening_an_fd_larger_than_savings_is_rejected()
    {
        var id = AddCustomer(balance: 5000m);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.Open(id, 10000m, months: 12));

        Assert.Equal(5000m, AccountOf(id).Balance);
        using var db = NewDb();
        Assert.Empty(db.FixedDeposits);
    }

    [Fact]
    public async Task Early_closure_pays_interest_at_the_rate_minus_one_percent()
    {
        var id = AddCustomer(balance: 10000m);
        await service.Open(id, 10000m, months: 12);

        clock.Advance(TimeSpan.FromDays(30));   // 31 January 2026
        await service.Close(id, OnlyFdOf(id).Id);

        // 10,000 × 5% × 30 / 365 = 41.10 (6% contract rate minus the 1% penalty).
        var fd = OnlyFdOf(id);
        Assert.Equal("Withdrawn", fd.Status);
        Assert.Equal(41.10m, fd.AccruedInterest);
        Assert.Equal(10041.10m, fd.Payout);
        Assert.Equal(10041.10m, AccountOf(id).Balance);
        Assert.Equal("FD Early Close", TransactionsOf(id).Last().Type);
    }

    [Fact]
    public async Task Maturity_is_paid_once_even_if_processing_runs_again()
    {
        var id = AddCustomer(balance: 10000m);
        await service.Open(id, 10000m, months: 12);

        clock.Advance(TimeSpan.FromDays(365));  // 1 January 2027, the maturity date
        await service.ProcessInterest();
        await service.ProcessInterest();        // second run must not pay again

        var fd = OnlyFdOf(id);
        Assert.Equal("Matured", fd.Status);
        Assert.Equal(600m, fd.AccruedInterest);
        Assert.Equal(10600m, fd.Payout);
        Assert.Equal(10600m, AccountOf(id).Balance);
        Assert.Single(TransactionsOf(id), t => t.Type == "FD Maturity");
    }

    [Fact]
    public async Task Interest_processing_before_maturity_only_updates_accrued_interest()
    {
        var id = AddCustomer(balance: 10000m);
        await service.Open(id, 10000m, months: 12);

        clock.Advance(TimeSpan.FromDays(30));
        await service.ProcessInterest();

        var fd = OnlyFdOf(id);
        Assert.Equal("Active", fd.Status);
        Assert.Equal(49.32m, fd.AccruedInterest);   // 10,000 × 6% × 30 / 365
        Assert.Equal(0m, AccountOf(id).Balance);   // nothing paid to savings yet
    }

    [Fact]
    public async Task Customer_cannot_close_another_customers_fd()
    {
        var owner = AddCustomer(balance: 10000m, email: "owner@example.com");
        var other = AddCustomer(balance: 0m, email: "other@example.com");
        await service.Open(owner, 10000m, months: 12);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.Close(other, OnlyFdOf(owner).Id));

        Assert.Equal("Active", OnlyFdOf(owner).Status);
    }
}
