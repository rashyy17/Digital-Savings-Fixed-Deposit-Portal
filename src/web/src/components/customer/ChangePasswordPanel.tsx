import { useState, type FormEvent } from 'react';

type Props = {
  busy: boolean;
  onChangePassword: (current: string, next: string, confirm: string) => Promise<boolean>;
};

export default function ChangePasswordPanel({ busy, onChangePassword }: Props) {
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [confirm, setConfirm] = useState('');

  function submit(e: FormEvent) {
    e.preventDefault();
    // On success the user is signed out and this panel disappears.
    onChangePassword(current, next, confirm);
  }

  return (
    <section className="panel">
      <h2>Change password</h2>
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
        <button disabled={busy}>Update password</button>
      </form>
      <small>Changing your password requires you to sign in again.</small>
    </section>
  );
}
