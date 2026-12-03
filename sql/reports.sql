-- 1. FD maturity value, simple interest ACT/365 (not compound).
SELECT Id, Principal, AnnualRate, OpenedOn, MaturesOn,
 CAST(Principal + ROUND(Principal * AnnualRate / 100.0 * DATEDIFF(day,OpenedOn,MaturesOn) / 365.0,2) AS decimal(18,2)) AS ProjectedMaturityValue
FROM dbo.FixedDeposits;

-- 2. Read-only interest accrual calculation for all active FDs as of UTC today.
-- The API owns the writes, including atomic maturity credit and transaction history.
DECLARE @AsOf date = CAST(SYSUTCDATETIME() AS date);
SELECT Id, AccruedInterest AS StoredInterest,
 CAST(ROUND(Principal * AnnualRate / 100.0 *
 CASE WHEN @AsOf < OpenedOn THEN 0 WHEN @AsOf > MaturesOn THEN DATEDIFF(day,OpenedOn,MaturesOn) ELSE DATEDIFF(day,OpenedOn,@AsOf) END / 365.0,2) AS decimal(18,2)) AS CalculatedInterest
FROM dbo.FixedDeposits WHERE Status='Active';

-- 3. Customer-wise deposit summary; aggregate first to avoid duplicating balances.
WITH ActiveFd AS (
 SELECT AccountId, SUM(Principal) AS Principal, SUM(AccruedInterest) AS AccruedInterest
 FROM dbo.FixedDeposits WHERE Status='Active' GROUP BY AccountId
)
SELECT c.Id,c.Name,c.Email,COALESCE(a.Balance,0) AS SavingsBalance,
 COALESCE(f.Principal,0) AS ActiveFdPrincipal, COALESCE(f.AccruedInterest,0) AS AccruedInterest,
 COALESCE(a.Balance,0)+COALESCE(f.Principal,0) AS TotalDeposits
FROM dbo.Customers c LEFT JOIN dbo.Accounts a ON c.Id=a.CustomerId
LEFT JOIN ActiveFd f ON a.Id=f.AccountId WHERE c.Role='Customer';
