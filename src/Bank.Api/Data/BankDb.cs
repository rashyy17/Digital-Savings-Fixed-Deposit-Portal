using Bank.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Bank.Api.Data;

public class BankDb(DbContextOptions<BankDb> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<SavingsAccount> Accounts => Set<SavingsAccount>();
    public DbSet<BankTransaction> Transactions => Set<BankTransaction>();
    public DbSet<FixedDeposit> FixedDeposits => Set<FixedDeposit>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Customers
        b.Entity<Customer>().HasIndex(x => x.Email).IsUnique();
        b.Entity<Customer>().Property(x => x.Email).HasMaxLength(254);
        b.Entity<Customer>().Property(x => x.Name).HasMaxLength(100);
        b.Entity<Customer>().Property(x => x.Role).HasMaxLength(20);
        b.Entity<Customer>().ToTable(t => t.HasCheckConstraint("CK_Customers_Role", "[Role] IN ('Customer','Admin')"));

        // Savings accounts (one per customer)
        b.Entity<SavingsAccount>()
            .HasOne(x => x.Customer)
            .WithOne(x => x.Account)
            .HasForeignKey<SavingsAccount>(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<SavingsAccount>().Property(x => x.Balance).HasPrecision(18, 2);
        b.Entity<SavingsAccount>().Property(x => x.Version).IsRowVersion();
        b.Entity<SavingsAccount>().ToTable(t => t.HasCheckConstraint("CK_Accounts_Balance", "[Balance] >= 0"));

        // Transactions
        b.Entity<BankTransaction>().Property(x => x.Amount).HasPrecision(18, 2);
        b.Entity<BankTransaction>().Property(x => x.BalanceAfter).HasPrecision(18, 2);
        b.Entity<BankTransaction>().Property(x => x.Type).HasMaxLength(30);
        b.Entity<BankTransaction>().HasIndex(x => new { x.AccountId, x.CreatedAt });
        b.Entity<BankTransaction>()
            .HasOne(x => x.Account)
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<BankTransaction>()
            .HasOne(x => x.FixedDeposit)
            .WithMany()
            .HasForeignKey(x => x.FixedDepositId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fixed deposits
        b.Entity<FixedDeposit>().Property(x => x.Principal).HasPrecision(18, 2);
        b.Entity<FixedDeposit>().Property(x => x.AnnualRate).HasPrecision(5, 2);
        b.Entity<FixedDeposit>().Property(x => x.AccruedInterest).HasPrecision(18, 2);
        b.Entity<FixedDeposit>().Property(x => x.Payout).HasPrecision(18, 2);
        b.Entity<FixedDeposit>().Property(x => x.Status).HasMaxLength(20);
        b.Entity<FixedDeposit>().Property(x => x.Version).IsRowVersion();
        b.Entity<FixedDeposit>()
            .HasOne(x => x.Account)
            .WithMany()
            .HasForeignKey(x => x.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<FixedDeposit>().HasIndex(x => new { x.Status, x.MaturesOn });
        b.Entity<FixedDeposit>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_FD_Principal", "[Principal] > 0 AND [AnnualRate] >= 0 AND [AccruedInterest] >= 0");
            t.HasCheckConstraint("CK_FD_Status", "[Status] IN ('Active','Matured','Withdrawn')");
            t.HasCheckConstraint("CK_FD_Dates", "[MaturesOn] > [OpenedOn]");
        });
    }

    /// <summary>Creates the demo customer and admin on first startup, using passwords from configuration.</summary>
    public static async Task SeedAsync(BankDb db, IConfiguration cfg)
    {
        if (await db.Customers.AnyAsync())
            return;

        var customerPassword = cfg["Demo:CustomerPassword"];
        var adminPassword = cfg["Demo:AdminPassword"];
        if (customerPassword is null || adminPassword is null
            || customerPassword.Length < 12 || adminPassword.Length < 12
            || customerPassword == adminPassword)
        {
            throw new InvalidOperationException(
                "Set distinct Demo__CustomerPassword and Demo__AdminPassword (12+ characters each) before first startup.");
        }

        var hasher = new PasswordHasher<Customer>();
        var seeds = new[]
        {
            ("Demo Customer", "customer@example.com", "Customer"),
            ("Demo Admin", "admin@example.com", "Admin"),
        };

        foreach (var (name, email, role) in seeds)
        {
            var u = new Customer { Name = name, Email = email, Role = role };
            u.PasswordHash = hasher.HashPassword(u, role == "Admin" ? adminPassword : customerPassword);
            if (role == "Customer")
                u.Account = new SavingsAccount { Balance = 0m };
            db.Customers.Add(u);
        }

        await db.SaveChangesAsync();
    }
}
