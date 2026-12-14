import { useState, type FormEvent } from 'react';
import { isStrongPassword } from '../../password';
import PasswordRules from '../PasswordRules';
import PasswordInput from '../PasswordInput';

type Props = {
  busy: boolean;
  onAddCustomer: (name: string, email: string, password: string) => Promise<boolean>;
};

export default function AddCustomerForm({ busy, onAddCustomer }: Props) {
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');

  async function submit(e: FormEvent) {
    e.preventDefault();
    if (await onAddCustomer(name, email, password)) {
      setName('');
      setEmail('');
      setPassword('');
    }
  }

  return (
    <section className="panel">
      <h2>Add customer</h2>
      <p>Create a demo customer and a savings account with zero opening balance.</p>
      <form onSubmit={submit}>
        <label>
          Full name
          <input
            required
            maxLength={100}
            autoComplete="off"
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
            autoComplete="off"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
          />
        </label>
        <label>
          Initial password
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
        <button disabled={busy || !isStrongPassword(password)}>Add customer</button>
      </form>
      <small>
        Demo onboarding only. Share the initial password securely; no KYC or password reset is
        implemented.
      </small>
    </section>
  );
}
