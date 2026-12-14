import type { User } from '../types';

type Props = {
  user: User | null;
  busy: boolean;
  onLogout: () => void;
};

export default function Header({ user, busy, onLogout }: Props) {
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
          <button className="secondary" disabled={busy} onClick={onLogout}>
            Sign out
          </button>
        </div>
      )}
    </header>
  );
}
