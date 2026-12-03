-- Reference SQL Server schema. Run on a new empty database only if provisioning manually.
-- Normal demo startup provisions equivalent tables with EF Core EnsureCreated.
CREATE TABLE dbo.Customers (
 Id int IDENTITY PRIMARY KEY, Name nvarchar(100) NOT NULL, Email nvarchar(254) NOT NULL,
 PasswordHash nvarchar(max) NOT NULL, Role nvarchar(20) NOT NULL,
 CONSTRAINT CK_Customers_Role CHECK (Role IN ('Customer','Admin'))
);
CREATE UNIQUE INDEX IX_Customers_Email ON dbo.Customers(Email);
CREATE TABLE dbo.Accounts (
 Id int IDENTITY PRIMARY KEY, CustomerId int NOT NULL REFERENCES dbo.Customers(Id),
 Balance decimal(18,2) NOT NULL, Version rowversion NOT NULL,
 CONSTRAINT CK_Accounts_Balance CHECK (Balance>=0)
);
CREATE UNIQUE INDEX IX_Accounts_CustomerId ON dbo.Accounts(CustomerId);
CREATE TABLE dbo.FixedDeposits (
 Id int IDENTITY PRIMARY KEY, AccountId int NOT NULL REFERENCES dbo.Accounts(Id),
 Principal decimal(18,2) NOT NULL, TenureMonths int NOT NULL, AnnualRate decimal(5,2) NOT NULL,
 OpenedOn date NOT NULL, MaturesOn date NOT NULL, AccruedInterest decimal(18,2) NOT NULL,
 Payout decimal(18,2) NULL, ClosedOn date NULL, Status nvarchar(20) NOT NULL, Version rowversion NOT NULL,
 CONSTRAINT CK_FD_Principal CHECK (Principal>0 AND AnnualRate>=0 AND AccruedInterest>=0),
 CONSTRAINT CK_FD_Status CHECK (Status IN ('Active','Matured','Withdrawn')),
 CONSTRAINT CK_FD_Dates CHECK (MaturesOn>OpenedOn)
);
CREATE INDEX IX_FixedDeposits_AccountId ON dbo.FixedDeposits(AccountId);
CREATE INDEX IX_FixedDeposits_Status_MaturesOn ON dbo.FixedDeposits(Status,MaturesOn);
CREATE TABLE dbo.Transactions (
 Id bigint IDENTITY PRIMARY KEY, AccountId int NOT NULL REFERENCES dbo.Accounts(Id),
 Type nvarchar(30) NOT NULL, Amount decimal(18,2) NOT NULL, BalanceAfter decimal(18,2) NOT NULL,
 CreatedAt datetimeoffset NOT NULL, FixedDepositId int NULL REFERENCES dbo.FixedDeposits(Id)
);
CREATE INDEX IX_Transactions_AccountId_CreatedAt ON dbo.Transactions(AccountId,CreatedAt);
CREATE INDEX IX_Transactions_FixedDepositId ON dbo.Transactions(FixedDepositId);
