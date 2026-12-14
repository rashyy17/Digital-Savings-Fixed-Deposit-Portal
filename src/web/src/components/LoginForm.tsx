import { useState, type FormEvent } from 'react';
import PasswordInput from './PasswordInput';

type Props = {
  busy: boolean;
  onLogin: (email: string, password: string) => Promise<boolean>;
  onShowRegister: () => void;
};

export default function LoginForm({ busy, onLogin, onShowRegister }: Props) {
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (await onLogin(email, password)) setPassword('');
  }

  return (
    <section className="login panel">
      <div className="eyebrow">DEMO BANKING</div>
      <h1>Welcome back</h1>
      <p>Sign in to manage your savings and fixed deposits.</p>
      <form onSubmit={submit}>
        <label>
          Email
          <input
            type="email"
            required
            autoComplete="username"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
          />
        </label>
        <label>
          Password
          <PasswordInput
            required
            autoComplete="current-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </label>
        <button disabled={busy}>Sign in</button>
      </form>
      <small>
        New here?{' '}
        <button type="button" className="link" onClick={onShowRegister}>
          Create an account
        </button>
      </small>
    </section>
  );
}
