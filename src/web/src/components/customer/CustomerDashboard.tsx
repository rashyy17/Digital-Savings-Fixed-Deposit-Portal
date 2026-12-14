import type { Dashboard, Offer, TransactionPage } from '../../types';
import { money } from '../../format';
import MoveMoneyPanel from './MoveMoneyPanel';
import OpenFdPanel from './OpenFdPanel';
import FixedDepositTable from './FixedDepositTable';
import TransactionHistory from './TransactionHistory';
import ChangePasswordPanel from './ChangePasswordPanel';

type Props = {
  dashboard: Dashboard | null;
  offers: Offer[];
  history: TransactionPage | null;
  busy: boolean;
  onRefresh: () => void;
  onAction: (path: string, body: unknown, message: string) => Promise<void>;
  onMovePage: (page: number) => void;
  onChangePassword: (current: string, next: string, confirm: string) => Promise<boolean>;
};

export default function CustomerDashboard(props: Props) {
  const { dashboard, offers, history, busy, onRefresh, onAction, onMovePage, onChangePassword } =
    props;
  const activeFds = dashboard?.fixedDeposits.filter((f) => f.status === 'Active') ?? [];

  return (
    <>
      <div className="page-title">
        <div>
          <div className="eyebrow">CUSTOMER DASHBOARD</div>
          <h1>Your savings</h1>
        </div>
        <button className="secondary" disabled={busy} onClick={onRefresh}>
          Refresh
        </button>
      </div>

      {dashboard && (
        <>
          <div className="summary">
            <div className="balance">
              <small>AVAILABLE SAVINGS</small>
              <strong>{money(dashboard.balance)}</strong>
              <span>Available to withdraw or invest</span>
            </div>
            <div className="panel metric">
              <small>ACTIVE FIXED DEPOSITS</small>
              <strong>{money(activeFds.reduce((sum, f) => sum + f.principal, 0))}</strong>
              <span>{activeFds.length} active deposits</span>
            </div>
          </div>

          <div className="two">
            <MoveMoneyPanel busy={busy} onAction={onAction} />
            <OpenFdPanel offers={offers} busy={busy} onAction={onAction} />
          </div>

          <FixedDepositTable deposits={dashboard.fixedDeposits} busy={busy} onAction={onAction} />
          <TransactionHistory history={history} busy={busy} onMovePage={onMovePage} />
          <ChangePasswordPanel busy={busy} onChangePassword={onChangePassword} />
        </>
      )}
    </>
  );
}
