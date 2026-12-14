// Shapes of the JSON returned by the ASP.NET Core API (see BankService.cs).

export type Role = 'Customer' | 'Admin';

export type User = {
  name: string;
  role: Role;
};

export type FixedDeposit = {
  id: number;
  principal: number;
  tenureMonths: number;
  annualRate: number;
  openedOn: string;
  maturesOn: string;
  accruedInterest: number;
  maturityValue: number;
  status: string;
  payout: number | null;
  closedOn: string | null;
};

export type Transaction = {
  id: number;
  type: string;
  amount: number;
  balanceAfter: number;
  createdAt: string;
  fixedDepositId: number | null;
};

export type Dashboard = {
  balance: number;
  transactions: Transaction[];
  fixedDeposits: FixedDeposit[];
};

export type Offer = {
  tenureMonths: number;
  annualRate: number;
};

export type TransactionPage = {
  page: number;
  pageSize: number;
  total: number;
  totalPages: number;
  items: Transaction[];
};

export type CustomerSummary = {
  id: number;
  name: string;
  email: string;
  savingsBalance: number;
  activeFdPrincipal: number;
};

export type AdminReport = {
  customers: CustomerSummary[];
  activeFixedDeposits: { customer: string; deposit: FixedDeposit }[];
  totalSavings: number;
  totalFdPrincipal: number;
  totalDeposits: number;
};

export type InterestRunResult = {
  asOf: string;
  accrued: number;
  matured: number;
  conflicts: number;
};
