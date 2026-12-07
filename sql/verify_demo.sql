-- Read-only checks. Run after acceptance testing with no concurrent demo activity.
SET NOCOUNT ON;
SELECT DB_NAME() AS DatabaseName;
-- Omit password hashes and all secrets.
SELECT c.Id, c.Name, c.Email, c.Role, a.Balance
FROM dbo.Customers c LEFT JOIN dbo.Accounts a ON a.CustomerId=c.Id
ORDER BY c.Id;

-- No discrepancies expected: every account begins at zero; transactions are signed.
SELECT a.Id AS AccountId, a.Balance, COALESCE(t.NetAmount,0) AS NetTransactions
FROM dbo.Accounts a
LEFT JOIN (SELECT AccountId, SUM(Amount) AS NetAmount FROM dbo.Transactions GROUP BY AccountId) t ON t.AccountId=a.Id
WHERE a.Balance<>COALESCE(t.NetAmount,0);

-- Each FD should have one opening transaction and at most one settlement.
SELECT f.Id, f.Status, COALESCE(t.Opens,0) AS OpenCount, COALESCE(t.Settlements,0) AS SettlementCount
FROM dbo.FixedDeposits f
LEFT JOIN (SELECT FixedDepositId,
 SUM(CASE WHEN Type='FD Open' THEN 1 ELSE 0 END) AS Opens,
 SUM(CASE WHEN Type IN ('FD Early Close','FD Maturity') THEN 1 ELSE 0 END) AS Settlements
 FROM dbo.Transactions WHERE FixedDepositId IS NOT NULL GROUP BY FixedDepositId) t ON t.FixedDepositId=f.Id
WHERE COALESCE(t.Opens,0)<>1 OR COALESCE(t.Settlements,0)<>CASE WHEN f.Status='Active' THEN 0 ELSE 1 END;

-- Compare with the admin dashboard (all customers, not only QA customers).
WITH S AS (SELECT COALESCE(SUM(a.Balance),0) AS Savings FROM dbo.Accounts a JOIN dbo.Customers c ON a.CustomerId=c.Id WHERE c.Role='Customer'),
 F AS (SELECT COALESCE(SUM(f.Principal),0) AS ActivePrincipal FROM dbo.FixedDeposits f JOIN dbo.Accounts a ON a.Id=f.AccountId JOIN dbo.Customers c ON c.Id=a.CustomerId WHERE c.Role='Customer' AND f.Status='Active')
SELECT Savings,ActivePrincipal,Savings+ActivePrincipal AS TotalDeposits FROM S CROSS JOIN F;
