import { useState } from 'react';
import type { Offer } from '../../types';
import { isValidAmount } from '../../format';

type Props = {
  offers: Offer[];
  busy: boolean;
  onAction: (path: string, body: unknown, message: string) => Promise<void>;
};

export default function OpenFdPanel({ offers, busy, onAction }: Props) {
  const [principal, setPrincipal] = useState('');
  const [chosenMonths, setChosenMonths] = useState(12);

  // Rates come from the backend; fall back to the first offer if the choice is not offered.
  const months = offers.some((o) => o.tenureMonths === chosenMonths)
    ? chosenMonths
    : (offers[0]?.tenureMonths ?? 12);

  return (
    <section className="panel">
      <h2>Open a fixed deposit</h2>
      <label>
        Principal (INR)
        <input
          type="number"
          min="0.01"
          step="0.01"
          value={principal}
          onChange={(e) => setPrincipal(e.target.value)}
        />
      </label>
      <label>
        Tenure
        <select value={months} onChange={(e) => setChosenMonths(Number(e.target.value))}>
          {offers.map((o) => (
            <option key={o.tenureMonths} value={o.tenureMonths}>
              {o.tenureMonths} months · {o.annualRate}% p.a.
            </option>
          ))}
        </select>
      </label>
      <small>
        Simple interest, actual days / 365. Early closure reduces the annual rate by 1 percentage
        point.
      </small>
      <button
        disabled={busy || !isValidAmount(principal) || !offers.length}
        onClick={() =>
          onAction(
            '/fds',
            { amount: Number(principal), tenureMonths: months },
            'Fixed deposit opened.',
          )
        }
      >
        Open fixed deposit
      </button>
    </section>
  );
}
