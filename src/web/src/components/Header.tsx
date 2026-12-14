import type { User } from '../types';

export type CustomerPage = 'dashboard' | 'password';

type Props = {
  user: User | null;
  busy: boolean;
  page: CustomerPage;
  onNavigate: (page: CustomerPage) => void;
  onLogout: () => void;
};

export default function Header({ user, busy, page, onNavigate, onLogout }: Props) {
  return (
    <header>
      <div className="brand">
        <span className="mark">S</span>
        <div>
          Digital Savings <small>FIXED DEPOSIT PORTAL</small>
        </div>
      </div>
      {user && (
        <div className="session">
          <span>
            {user.name} · {user.role}
          </span>
          {user.role === 'Customer' &&
            (page === 'dashboard' ? (
              <button className="secondary" disabled={busy} onClick={() => onNavigate('password')}>
                Change password
              </button>
            ) : (
              <button className="secondary" disabled={busy} onClick={() => onNavigate('dashboard')}>
                Dashboard
              </button>
            ))}
          <button className="secondary" disabled={busy} onClick={onLogout}>
            Sign out
          </button>
        </div>
      )}
    </header>
  );
}
