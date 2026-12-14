import { useState } from 'react';
import { isValidAmount } from '../../format';

type Props = {
  busy: boolean;
  onAction: (path: string, body: unknown, message: string) => Promise<void>;
};

export default function MoveMoneyPanel({ busy, onAction }: Props) {
  const [amount, setAmount] = useState('');
  const disabled = busy || !isValidAmount(amount);

  return (
    <section className="panel">
      <h2>Move money</h2>
      <label>
        Amount (INR)
        <input
          type="number"
          min="0.01"
          step="0.01"
          value={amount}
          onChange={(e) => setAmount(e.target.value)}
        />
      </label>
      <div className="buttons">
        <button
          disabled={disabled}
          onClick={() => onAction('/deposit', { amount: Number(amount) }, 'Deposit recorded.')}
        >
          Deposit
        </button>
        <button
          className="secondary"
          disabled={disabled}
          onClick={() => onAction('/withdraw', { amount: Number(amount) }, 'Withdrawal recorded.')}
        >
          Withdraw
        </button>
      </div>
      <small>Demo funds only; no payment provider is connected.</small>
    </section>
  );
}
