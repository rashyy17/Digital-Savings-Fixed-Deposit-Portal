import { useState, type FormEvent } from 'react';
import { isStrongPassword } from '../../password';
import PasswordRules from '../PasswordRules';

type Props = {
  busy: boolean;
  onChangePassword: (current: string, next: string, confirm: string) => Promise<boolean>;
  onBack: () => void;
};

export default function ChangePasswordPage({ busy, onChangePassword, onBack }: Props) {
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [confirm, setConfirm] = useState('');

  const mismatch = confirm.length > 0 && next !== confirm;
  const canSubmit = !busy && current.length > 0 && isStrongPassword(next) && next === confirm;

  function submit(e: FormEvent) {
    e.preventDefault();
    // On success the user is signed out and sent back to the sign-in page.
    onChangePassword(current, next, confirm);
  }

  return (
    <>
      <div className="page-title">
        <div>
          <div className="eyebrow">ACCOUNT SECURITY</div>
          <h1>Change password</h1>
        </div>
        <button className="secondary" disabled={busy} onClick={onBack}>
          Back to dashboard
        </button>
      </div>

      <section className="panel narrow">
        <form onSubmit={submit}>
          <label>
            Current password
            <input
              type="password"
              required
              maxLength={256}
              autoComplete="current-password"
              value={current}
              onChange={(e) => setCurrent(e.target.value)}
            />
          </label>
          <label>
            New password
            <input
              type="password"
              required
              minLength={12}
              maxLength={256}
              autoComplete="new-password"
              value={next}
              onChange={(e) => setNext(e.target.value)}
            />
          </label>
          <PasswordRules password={next} />
          <label>
            Confirm new password
            <input
              type="password"
              required
              minLength={12}
              maxLength={256}
              autoComplete="new-password"
              value={confirm}
              onChange={(e) => setConfirm(e.target.value)}
            />
          </label>
          {mismatch && <p className="field-error">The new passwords do not match.</p>}
          <button disabled={!canSubmit}>Update password</button>
        </form>
        <small>Changing your password signs you out. Sign in again with the new password.</small>
      </section>
    </>
  );
}
