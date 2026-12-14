import { useState, type FormEvent } from 'react';
import { isStrongPassword } from '../password';
import PasswordRules from './PasswordRules';
import PasswordInput from './PasswordInput';

type Props = {
  busy: boolean;
  onRegister: (
    name: string,
    email: string,
    password: string,
    confirmPassword: string,
  ) => Promise<boolean>;
  onShowLogin: () => void;
};

/** Public sign-up form. The server always creates a Customer with a zero-balance savings account. */
export default function RegisterForm({ busy, onRegister, onShowLogin }: Props) {
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (await onRegister(name, email, password, confirmPassword)) {
      setPassword('');
      setConfirmPassword('');
    }
  }

  return (
    <section className="login panel">
      <div className="eyebrow">DEMO BANKING</div>
      <h1>Create an account</h1>
      <p>
        Open a savings account with a zero opening balance. You can deposit and open FDs straight
        away.
      </p>
      <form onSubmit={submit}>
        <label>
          Full name
          <input
            required
            maxLength={100}
            autoComplete="name"
            value={name}
            onChange={(e) => setName(e.target.value)}
          />
        </label>
        <label>
          Email
          <input
            type="email"
            required
            maxLength={254}
            autoComplete="email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
          />
        </label>
        <label>
          Password
          <PasswordInput
            required
            minLength={12}
            maxLength={256}
            autoComplete="new-password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </label>
        <PasswordRules password={password} />
        <label>
          Confirm password
          <PasswordInput
            required
            maxLength={256}
            autoComplete="new-password"
            value={confirmPassword}
            onChange={(e) => setConfirmPassword(e.target.value)}
          />
        </label>
        <button disabled={busy || !isStrongPassword(password)}>Create account</button>
      </form>
      <small>
        Already have an account?{' '}
        <button type="button" className="link" onClick={onShowLogin}>
          Sign in
        </button>
      </small>
    </section>
  );
}
