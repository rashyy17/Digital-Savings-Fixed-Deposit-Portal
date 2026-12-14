import type { AdminReport } from '../../types';
import { money } from '../../format';
import AddCustomerForm from './AddCustomerForm';

type Props = {
  report: AdminReport | null;
  busy: boolean;
  onProcessInterest: () => void;
  onAddCustomer: (name: string, email: string, password: string) => Promise<boolean>;
};

export default function AdminPanel({ report, busy, onProcessInterest, onAddCustomer }: Props) {
  return (
    <>
      <div className="page-title">
        <div>
          <div className="eyebrow">ADMINISTRATION</div>
          <h1>Deposit portfolio</h1>
          <small>
            Automatic interest processing runs on startup and hourly by default while the server is
            running.
          </small>
        </div>
        <button disabled={busy} onClick={onProcessInterest}>
          Process interest
        </button>
      </div>

      {report && (
        <>
          <div className="summary three">
            <Metric label="Total deposits" value={report.totalDeposits} />
            <Metric label="Savings balances" value={report.totalSavings} />
            <Metric label="Active FD principal" value={report.totalFdPrincipal} />
          </div>

          <AddCustomerForm busy={busy} onAddCustomer={onAddCustomer} />

          <section className="panel">
            <h2>Customer summary</h2>
            <div className="tablewrap">
              <table>
                <thead>
                  <tr>
                    <th>Customer</th>
                    <th>Email</th>
                    <th>Savings</th>
                    <th>Active FD principal</th>
                  </tr>
                </thead>
                <tbody>
                  {report.customers.map((c) => (
                    <tr key={c.id}>
                      <td>{c.name}</td>
                      <td>{c.email}</td>
                      <td>{money(c.savingsBalance)}</td>
                      <td>{money(c.activeFdPrincipal)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>

          <section className="panel">
            <h2>Active fixed deposits</h2>
            <div className="tablewrap">
              <table>
                <thead>
                  <tr>
                    <th>Customer</th>
                    <th>ID</th>
                    <th>Principal</th>
                    <th>Rate</th>
                    <th>Maturity</th>
                    <th>Accrued interest</th>
                  </tr>
                </thead>
                <tbody>
                  {report.activeFixedDeposits.map(({ customer, deposit: f }) => (
                    <tr key={f.id}>
                      <td>{customer}</td>
                      <td>FD-{f.id}</td>
                      <td>{money(f.principal)}</td>
                      <td>{f.annualRate}%</td>
                      <td>{f.maturesOn}</td>
                      <td>{money(f.accruedInterest)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {!report.activeFixedDeposits.length && <p>No active deposits.</p>}
            </div>
          </section>
        </>
      )}
    </>
  );
}

function Metric({ label, value }: { label: string; value: number }) {
  return (
    <div className="panel metric">
      <small>{label}</small>
      <strong>{money(value)}</strong>
    </div>
  );
}
