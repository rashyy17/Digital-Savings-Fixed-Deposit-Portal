import { useEffect, useState } from 'react';
import { api } from './api';
import type {
  AdminReport,
  Dashboard,
  InterestRunResult,
  Offer,
  TransactionPage,
  User,
} from './types';
import Header, { type CustomerPage } from './components/Header';
import LoginForm from './components/LoginForm';
import RegisterForm from './components/RegisterForm';
import CustomerDashboard from './components/customer/CustomerDashboard';
import ChangePasswordPage from './components/customer/ChangePasswordPage';
import AdminPanel from './components/admin/AdminPanel';

const PAGE_SIZE = 20;

export default function App() {
  // Who is signed in, and the data shown to them.
  const [user, setUser] = useState<User | null>(null);
  const [dashboard, setDashboard] = useState<Dashboard | null>(null);
  const [offers, setOffers] = useState<Offer[]>([]);
  const [history, setHistory] = useState<TransactionPage | null>(null);
  const [report, setReport] = useState<AdminReport | null>(null);
  const [page, setPage] = useState<CustomerPage>('dashboard');
  const [showRegister, setShowRegister] = useState(false);

  // UI status.
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  /** Reloads everything the signed-in user can see. */
  async function refresh(u: User) {
    if (u.role === 'Admin') {
      setReport(await api<AdminReport>('/admin/report'));
      return;
    }
    const [d, o, h] = await Promise.all([
      api<Dashboard>('/dashboard'),
      api<Offer[]>('/fd-options'),
      api<TransactionPage>(`/transactions?page=1&pageSize=${PAGE_SIZE}`),
    ]);
    setDashboard(d);
    setOffers(o);
    setHistory(h);
  }

  function clearSession() {
    setUser(null);
    setPage('dashboard');
    setDashboard(null);
    setReport(null);
    setHistory(null);
    setOffers([]);
  }

  /** Runs an action with the busy flag set and shows any error. Returns true on success. */
  async function run(fn: () => Promise<void>): Promise<boolean> {
    setBusy(true);
    setError('');
    setNotice('');
    try {
      await fn();
      return true;
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Request failed.');
      return false;
    } finally {
      setBusy(false);
    }
  }

  /** POSTs to the API, reloads the data, then shows a confirmation. */
  async function action(path: string, body: unknown, message: string) {
    await run(async () => {
      await api(path, body);
      if (user) await refresh(user);
      setNotice(message);
    });
  }

  // On first load, restore the session if the browser still has a valid cookie.
  useEffect(() => {
    api<User>('/me')
      .then(async (u) => {
        setUser(u);
        await refresh(u);
      })
      .catch(() => {})
      .finally(() => setLoading(false));
  }, []);

  const login = (email: string, password: string) =>
    run(async () => {
      const u = await api<User>('/login', { email, password });
      setUser(u);
      await refresh(u);
    });

  const register = (name: string, email: string, password: string, confirmPassword: string) =>
    run(async () => {
      if (password !== confirmPassword) throw new Error('Passwords do not match.');
      const u = await api<User>('/register', { name, email, password });
      setUser(u);
      setShowRegister(false);
      await refresh(u);
      setNotice('Account created. Welcome!');
    });

  /** Switches between the sign-in and create-account forms. */
  function showAuthForm(register: boolean) {
    setError('');
    setNotice('');
    setShowRegister(register);
  }

  const logout = () =>
    run(async () => {
      await api('/logout', {});
      clearSession();
    });

  const changePassword = (currentPassword: string, newPassword: string, confirmPassword: string) =>
    run(async () => {
      if (newPassword !== confirmPassword) throw new Error('New passwords do not match.');
      await api('/change-password', { currentPassword, newPassword });
      clearSession();
      setNotice('Password changed. Sign in with your new password.');
    });

  /** Switches between the customer's dashboard and change-password page. */
  function navigate(to: CustomerPage) {
    setError('');
    setNotice('');
    setPage(to);
  }

  const movePage = (pageNumber: number) =>
    run(async () => {
      setHistory(
        await api<TransactionPage>(`/transactions?page=${pageNumber}&pageSize=${PAGE_SIZE}`),
      );
    });

  const addCustomer = (name: string, email: string, password: string) =>
    run(async () => {
      await api('/admin/customers', { name, email, password });
      setNotice('Customer created. They can now sign in.');
      if (user) await refresh(user);
    });

  const processInterest = () =>
    run(async () => {
      const r = await api<InterestRunResult>('/admin/process-interest', {});
      if (user) await refresh(user);
      setNotice(
        `Processed ${r.asOf}: ${r.accrued} accrued, ${r.matured} matured, ${r.conflicts} conflicts. Re-run safely if needed.`,
      );
    });

  if (loading) return <main>Loading portal…</main>;

  return (
    <>
      <Header user={user} busy={busy} page={page} onNavigate={navigate} onLogout={logout} />
      <main>
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        {notice && (
          <p className="notice" role="status">
            {notice}
          </p>
        )}

        {!user && showRegister ? (
          <RegisterForm busy={busy} onRegister={register} onShowLogin={() => showAuthForm(false)} />
        ) : !user ? (
          <LoginForm busy={busy} onLogin={login} onShowRegister={() => showAuthForm(true)} />
        ) : user.role === 'Customer' && page === 'password' ? (
          <ChangePasswordPage
            busy={busy}
            onChangePassword={changePassword}
            onBack={() => navigate('dashboard')}
          />
        ) : user.role === 'Customer' ? (
          <CustomerDashboard
            dashboard={dashboard}
            offers={offers}
            history={history}
            busy={busy}
            onRefresh={() => run(() => refresh(user))}
            onAction={action}
            onMovePage={movePage}
          />
        ) : (
          <AdminPanel
            report={report}
            busy={busy}
            onProcessInterest={processInterest}
            onAddCustomer={addCustomer}
          />
        )}

        <footer>Digital Savings &amp; Fixed Deposit Portal · Demonstration only</footer>
      </main>
    </>
  );
}
