import type { TransactionPage } from '../../types';
import { money } from '../../format';

type Props = {
  history: TransactionPage | null;
  busy: boolean;
  onMovePage: (page: number) => void;
};

export default function TransactionHistory({ history, busy, onMovePage }: Props) {
  const items = history?.items ?? [];

  return (
    <section className="panel">
      <h2>Transaction history</h2>
      <div className="tablewrap">
        <table>
          <thead>
            <tr>
              <th>Date</th>
              <th>Type</th>
              <th>Amount</th>
              <th>Balance after</th>
            </tr>
          </thead>
          <tbody>
            {items.map((t) => (
              <tr key={t.id}>
                <td>{new Date(t.createdAt).toLocaleString()}</td>
                <td>{t.type}</td>
                <td className={t.amount < 0 ? 'negative' : 'positive'}>
                  {t.amount > 0 ? '+' : ''}
                  {money(t.amount)}
                </td>
                <td>{money(t.balanceAfter)}</td>
              </tr>
            ))}
          </tbody>
        </table>
        {!items.length && <p>No transactions yet.</p>}
      </div>

      {history && (
        <div className="buttons history-nav">
          <button
            className="secondary"
            disabled={busy || history.page <= 1}
            onClick={() => onMovePage(history.page - 1)}
          >
            Previous
          </button>
          <span>
            Page {history.page} of {history.totalPages} · {history.total} transactions
          </span>
          <button
            className="secondary"
            disabled={busy || history.page >= history.totalPages}
            onClick={() => onMovePage(history.page + 1)}
          >
            Next
          </button>
        </div>
      )}
    </section>
  );
}
