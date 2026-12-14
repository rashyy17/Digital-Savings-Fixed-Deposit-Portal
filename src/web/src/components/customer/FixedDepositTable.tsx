import type { FixedDeposit } from '../../types';
import { money } from '../../format';

type Props = {
  deposits: FixedDeposit[];
  busy: boolean;
  onAction: (path: string, body: unknown, message: string) => Promise<void>;
};

export default function FixedDepositTable({ deposits, busy, onAction }: Props) {
  function close(fd: FixedDeposit) {
    if (confirm('Close this deposit? Early closure may reduce earned interest.')) {
      onAction(`/fds/${fd.id}/close`, {}, 'Fixed deposit settled to savings.');
    }
  }

  return (
    <section className="panel">
      <h2>Fixed deposits</h2>
      <div className="tablewrap">
        <table>
          <thead>
            <tr>
              <th>ID</th>
              <th>Principal</th>
              <th>Rate</th>
              <th>Maturity</th>
              <th>Interest*</th>
              <th>Projected maturity</th>
              <th>Status</th>
              <th>Payout / action</th>
            </tr>
          </thead>
          <tbody>
            {deposits.map((f) => (
              <tr key={f.id}>
                <td>FD-{f.id}</td>
                <td>{money(f.principal)}</td>
                <td>{f.annualRate}%</td>
                <td>{f.maturesOn}</td>
                <td>{money(f.accruedInterest)}</td>
                <td>{money(f.maturityValue)}</td>
                <td>
                  <span className="tag">{f.status}</span>
                </td>
                <td>
                  {f.status === 'Active' ? (
                    <button className="secondary" disabled={busy} onClick={() => close(f)}>
                      Close
                    </button>
                  ) : (
                    money(f.payout ?? 0)
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {!deposits.length && <p>No fixed deposits yet.</p>}
      </div>
      <small>*Interest last processed or final paid interest for closed deposits.</small>
    </section>
  );
}
