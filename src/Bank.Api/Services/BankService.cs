using Bank.Api.Data;
using Bank.Api.Domain;
using Microsoft.EntityFrameworkCore;
namespace Bank.Api.Services;
public class BankService(BankDb db, TimeProvider clock) {
    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
    public static void ValidateAmount(decimal amount) {
        if(amount<=0 || amount>100_000_000m || Interest.Money(amount)!=amount) throw new ArgumentException("Enter a positive amount, at most 100,000,000, with no more than two decimals.");
    }
    private async Task<SavingsAccount> Account(int userId) => await db.Accounts.SingleOrDefaultAsync(x=>x.CustomerId==userId) ?? throw new KeyNotFoundException("Savings account not found.");
    private void Post(SavingsAccount a,decimal signed,string type,FixedDeposit? fd=null) {
        if(a.Balance+signed<0) throw new InvalidOperationException("Insufficient savings balance.");
        a.Balance+=signed;
        db.Transactions.Add(new BankTransaction{Account=a,Type=type,Amount=signed,BalanceAfter=a.Balance,CreatedAt=clock.GetUtcNow(),FixedDeposit=fd});
    }
    public async Task<object> Dashboard(int userId) {
        var a=await Account(userId);
        var tx=await db.Transactions.AsNoTracking().Where(x=>x.AccountId==a.Id).OrderByDescending(x=>x.CreatedAt).ThenByDescending(x=>x.Id).Take(20).Select(x=>new{x.Id,x.Type,x.Amount,x.BalanceAfter,x.CreatedAt,x.FixedDepositId}).ToListAsync();
        var fds=await db.FixedDeposits.AsNoTracking().Where(x=>x.AccountId==a.Id).OrderByDescending(x=>x.Id).ToListAsync();
        return new {a.Balance,Transactions=tx,FixedDeposits=fds.Select(View)};
    }
    public async Task<object> TransactionHistory(int userId,int page,int pageSize) {
        if(page<1 || pageSize<1 || pageSize>100) throw new ArgumentException("Page must be positive and page size must be 1–100.");
        var a=await Account(userId);
        var query=db.Transactions.AsNoTracking().Where(x=>x.AccountId==a.Id);
        var total=await query.CountAsync();
        var pages=Math.Max(1,(int)Math.Ceiling(total/(double)pageSize));
        page=Math.Min(page,pages);
        var items=await query.OrderByDescending(x=>x.CreatedAt).ThenByDescending(x=>x.Id)
            .Skip((page-1)*pageSize).Take(pageSize)
            .Select(x=>new{x.Id,x.Type,x.Amount,x.BalanceAfter,x.CreatedAt,x.FixedDepositId}).ToListAsync();
        return new{Page=page,PageSize=pageSize,Total=total,TotalPages=pages,Items=items};
    }
    public async Task<object> ChangeBalance(int userId,decimal amount,bool deposit) {
        ValidateAmount(amount); var a=await Account(userId);
        Post(a,deposit?amount:-amount,deposit?"Deposit":"Withdrawal");
        await db.SaveChangesAsync(); return new{a.Balance};
    }
    public async Task<object> Open(int userId,decimal amount,int months) {
        ValidateAmount(amount); var rate=Interest.Rate(months); var a=await Account(userId); var today=Today;
        var fd=new FixedDeposit{Account=a,Principal=amount,AnnualRate=rate,TenureMonths=months,OpenedOn=today,MaturesOn=today.AddMonths(months)};
        db.FixedDeposits.Add(fd); Post(a,-amount,"FD Open",fd);
        await db.SaveChangesAsync(); return View(fd);
    }
    public async Task<object> Close(int userId,int id) {
        var a=await Account(userId);
        var fd=await db.FixedDeposits.SingleOrDefaultAsync(x=>x.Id==id&&x.AccountId==a.Id) ?? throw new KeyNotFoundException("Fixed deposit not found.");
        if(fd.Status!="Active") throw new InvalidOperationException("Fixed deposit is already closed.");
        Settle(fd,a,Today); await db.SaveChangesAsync(); return View(fd);
    }
    private void Settle(FixedDeposit fd,SavingsAccount a,DateOnly today) {
        bool early=today<fd.MaturesOn; fd.AccruedInterest=Interest.Earned(fd,today,early);
        fd.Payout=fd.Principal+fd.AccruedInterest; fd.ClosedOn=today; fd.Status=early?"Withdrawn":"Matured";
        Post(a,fd.Payout.Value,early?"FD Early Close":"FD Maturity",fd);
    }
    public async Task<object> ProcessInterest(CancellationToken ct=default) {
        var today=Today; var ids=await db.FixedDeposits.AsNoTracking().Where(x=>x.Status=="Active").Select(x=>x.Id).ToListAsync(ct);
        int accrued=0,matured=0,conflicts=0;
        foreach(var id in ids) {
            ct.ThrowIfCancellationRequested();
            try {
                var fd=await db.FixedDeposits.Include(x=>x.Account).SingleAsync(x=>x.Id==id,ct);
                if(fd.Status!="Active") continue;
                if(today>=fd.MaturesOn) {Settle(fd,fd.Account,today);await db.SaveChangesAsync(ct);matured++;}
                else {var interest=Interest.Earned(fd,today);if(interest!=fd.AccruedInterest){fd.AccruedInterest=interest;await db.SaveChangesAsync(ct);accrued++;}}
            } catch(DbUpdateConcurrencyException){conflicts++;}
            finally {db.ChangeTracker.Clear();}
        }
        return new{AsOf=today,Accrued=accrued,Matured=matured,Conflicts=conflicts};
    }
    public static object View(FixedDeposit f)=>new{f.Id,f.Principal,f.TenureMonths,f.AnnualRate,f.OpenedOn,f.MaturesOn,f.AccruedInterest,MaturityValue=Interest.MaturityValue(f),f.Status,f.Payout,f.ClosedOn};
    public async Task<object> AdminReport() {
        var customers=await db.Customers.AsNoTracking().Where(c=>c.Role=="Customer").Select(c=>new{c.Id,c.Name,c.Email,SavingsBalance=c.Account==null?0m:c.Account.Balance,ActiveFdPrincipal=db.FixedDeposits.Where(f=>f.Account.CustomerId==c.Id&&f.Status=="Active").Sum(f=>(decimal?)f.Principal)??0m}).ToListAsync();
        var fds=await db.FixedDeposits.AsNoTracking().Include(x=>x.Account).ThenInclude(x=>x.Customer).Where(x=>x.Status=="Active").ToListAsync();
        var savings=customers.Sum(x=>x.SavingsBalance);var principal=customers.Sum(x=>x.ActiveFdPrincipal);
        return new{Customers=customers,ActiveFixedDeposits=fds.Select(f=>new{Customer=f.Account.Customer.Name,Deposit=View(f)}),TotalSavings=savings,TotalFdPrincipal=principal,TotalDeposits=savings+principal};
    }
}
