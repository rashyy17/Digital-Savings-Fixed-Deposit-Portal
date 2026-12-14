#!/usr/bin/env python3
"""Run against an isolated demo portal through localhost (SSH tunnel or EC2).
Creates three synthetic customer accounts each run (two by the admin, one self-registered). Never use on real banking data.
Standard library only. No passwords written to disk or displayed.
"""
import argparse
import calendar
import datetime as dt
from decimal import Decimal, ROUND_HALF_UP
import getpass
import http.cookiejar
import json
import secrets
import sys
import urllib.error
import urllib.request

D = lambda x: Decimal(str(x))
def money(x):
    return x.quantize(Decimal('0.01'), rounding=ROUND_HALF_UP)
def add_months(d, m):
    y, mo = divmod(d.year * 12 + d.month - 1 + m, 12)
    return dt.date(y, mo+1, min(d.day, calendar.monthrange(y, mo+1)[1]))

class Session:
    def __init__(self, base):
        self.base = base.rstrip('/')
        self.opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
    def request(self, path, body=None, expected=200, csrf=True):
        headers = {}
        data = None
        if body is not None:
            data = json.dumps(body).encode()
            headers['Content-Type'] = 'application/json'
            if csrf:
                headers['X-CSRF-TOKEN'] = self.request('/csrf')['token']
        req = urllib.request.Request(self.base + '/api' + path, data=data, headers=headers)
        try:
            with self.opener.open(req, timeout=25) as response:
                status, raw = response.status, response.read()
        except urllib.error.HTTPError as error:
            status, raw = error.code, error.read()
        if status != expected:
            raise RuntimeError(f'{path}: expected HTTP {expected}, got {status}')
        if raw and status < 300:
            return json.loads(raw, parse_float=Decimal)
        return None
    def login(self, email, password, role):
        result = self.request('/login', {'email': email, 'password': password})
        check(result['role'] == role, 'Login role')
        check(self.request('/me')['role'] == role, 'Session identity')

def strong_password():
    # Random part plus one of each required character class (upper, lower, digit, special).
    return secrets.token_urlsafe(18) + 'Aa1!'

def check(condition, label):
    if not condition:
        raise AssertionError(label)
    print('PASS:', label, flush=True)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--url', default='http://localhost:8080')
    parser.add_argument('--process-interest', action='store_true', help='Also process ALL active demo FDs, including pre-existing ones.')
    args = parser.parse_args()
    if args.url.rstrip('/') not in ('http://localhost:8080','http://127.0.0.1:8080'):
        parser.error('Use the local SSH tunnel or run on EC2 at localhost:8080.')
    print('Creates three synthetic customers and demo transactions; records remain in the database.')
    print('Run only on your demonstration database. No real funds.')
    if args.process_interest:
        print('Interest processing may also settle pre-existing mature demo FDs.')
    if input('Type YES to continue: ').strip() != 'YES':
        return 0
    admin = Session(args.url)
    check(admin.request('/health')['status'] == 'ok', 'API health')
    admin.request('/admin/report', expected=401)
    check(True, 'Anonymous admin request rejected (401)')
    password = getpass.getpass('Admin password: ')
    admin.login('admin@example.com', password, 'Admin')
    del password
    stamp = dt.datetime.now(dt.timezone.utc).strftime('%Y%m%d%H%M%S') + '-' + secrets.token_hex(3)
    emails = [f'qa-{stamp}-{i}@example.com' for i in (1,2)]
    pw = [strong_password() for _ in emails]
    for i, (email, p) in enumerate(zip(emails, pw), 1):
        result = admin.request('/admin/customers', {'name':f'QA Demo {stamp} {i}', 'email':email,'password':p})
        check(result['role']=='Customer' and result['email']==email, f'Admin creates customer {i}')
    admin.request('/admin/customers', {'name':'Weak password','email':f'weak-{stamp}@example.com','password':'alllowercase123456'}, expected=400)
    check(True, 'Admin cannot create a customer with a weak password (400)')
    admin.request('/admin/customers', {'name':'Duplicate','email':emails[0].upper(),'password':pw[0]}, expected=409)
    check(True, 'Duplicate email rejected (409)')
    first, second = Session(args.url), Session(args.url)
    first.request('/login', {'email':emails[0],'password':'incorrect-password'}, expected=401)
    check(True, 'Incorrect password rejected (401)')
    first.login(emails[0],pw[0],'Customer')
    second.login(emails[1],pw[1],'Customer')
    for i,s in enumerate((first,second),1):
        check(D(s.request('/dashboard')['balance'])==0, f'Customer {i} starts at zero')
    first.request('/admin/report', expected=403)
    admin.request('/transactions', expected=403)
    admin.request('/fd-options', expected=403)
    admin.request('/change-password', {}, expected=403)
    offers=first.request('/fd-options')
    check({o['tenureMonths']:D(o['annualRate']) for o in offers}=={3:D(4),6:D(5),12:D(6),24:D('6.5')}, 'Backend FD offers')
    # Public self-registration: always a Customer, signed in straight away.
    newcomer = Session(args.url)
    reg_email = f'qa-{stamp}-self@example.com'
    reg_pw = strong_password()
    result = newcomer.request('/register', {'name':f'QA Self {stamp}','email':reg_email,'password':reg_pw,'role':'Admin'})
    check(result['role']=='Customer', 'Self-registration creates a Customer, even if Admin is requested')
    check(newcomer.request('/me')['role']=='Customer', 'New customer is signed in after registering')
    check(D(newcomer.request('/dashboard')['balance'])==0, 'New customer starts at zero')
    newcomer.request('/admin/report', expected=403)
    check(True, 'Self-registered customer cannot open the admin report (403)')
    Session(args.url).request('/register', {'name':'Weak','email':f'weak-self-{stamp}@example.com','password':'alllowercase123456'}, expected=400)
    check(True, 'Self-registration rejects a weak password (400)')
    Session(args.url).request('/register', {'name':'Duplicate','email':reg_email.upper(),'password':reg_pw}, expected=409)
    check(True, 'Self-registration rejects a duplicate email (409)')
    Session(args.url).login(reg_email, reg_pw, 'Customer')
    first.request('/transactions?page=0', expected=400)
    first.request('/transactions?pageSize=101', expected=400)
    check(True, 'Invalid pagination rejected')
    first.request('/admin/customers', {'name':'Not authorised','email':'no@example.com','password':'NotAllowed1234'}, expected=403)
    first.request('/admin/process-interest', {}, expected=403)
    admin.request('/dashboard', expected=403)
    check(True, 'Customer/admin roles enforced (403)')
    first.request('/deposit', {'amount':1}, expected=400, csrf=False)
    check(True, 'Missing CSRF token rejected (400)')
    for value in (0,-1,1.001,100000001):
        first.request('/deposit', {'amount':value}, expected=400)
    check(True, 'Invalid amounts rejected (400)')
    first.request('/withdraw', {'amount':1}, expected=409)
    first.request('/fds', {'amount':1,'tenureMonths':12}, expected=409)
    check(True, 'Insufficient funds rejected (409)')
    for s, dep, wd in ((first,50000,5000),(second,30000,2000)):
        check(D(s.request('/deposit', {'amount':dep})['balance'])==dep, 'Deposit updates balance')
        check(D(s.request('/withdraw', {'amount':wd})['balance'])==dep-wd, 'Withdrawal updates balance')
    first.request('/fds', {'amount':1,'tenureMonths':5}, expected=400)
    check(True, 'Unsupported tenure rejected (400)')
    fds=[]
    for s, principal, months, rate in ((first,20000,12,6),(second,10000,6,5)):
        fd=s.request('/fds', {'amount':principal,'tenureMonths':months,'annualRate':20})
        start=dt.date.fromisoformat(fd['openedOn']); end=dt.date.fromisoformat(fd['maturesOn'])
        expected=D(principal)+money(D(principal)*D(rate)/100*D((end-start).days)/365)
        check(D(fd['principal'])==principal and D(fd['annualRate'])==rate and fd['status']=='Active', 'FD principal, rate and status')
        check(end==add_months(start,months) and D(fd['maturityValue'])==expected, 'FD maturity date and ACT/365 value')
        fds.append(fd)
    check(D(first.request('/dashboard')['balance'])==25000 and D(second.request('/dashboard')['balance'])==18000,'Independent savings balances')
    check({f['id'] for f in first.request('/dashboard')['fixedDeposits']}=={fds[0]['id']},'Customer 1 sees only own FD')
    check({f['id'] for f in second.request('/dashboard')['fixedDeposits']}=={fds[1]['id']},'Customer 2 sees only own FD')
    second.request(f"/fds/{fds[0]['id']}/close",{},expected=404)
    check(True,'Cross-customer FD closure denied (404)')
    # Extra FD opened and closed to exercise settlement without disturbing demo FDs.
    extra=first.request('/fds', {'amount':1000,'tenureMonths':3})
    closed=first.request(f"/fds/{extra['id']}/close",{})
    days=(dt.date.fromisoformat(closed['closedOn'])-dt.date.fromisoformat(closed['openedOn'])).days
    expected_interest=money(D(1000)*D(3)/100*D(days)/365)
    check(closed['status']=='Withdrawn' and D(closed['payout'])==D(1000)+expected_interest,'Early closure payout (rate reduced by one percentage point)')
    first.request(f"/fds/{extra['id']}/close",{},expected=409)
    check(True,'Repeat closure rejected (409)')
    dashboard=first.request('/dashboard')
    check(D(dashboard['balance'])==D(25000)+expected_interest,'Early payout credited once')
    tx=dashboard['transactions']
    check(len(tx)==5 and sum((D(t['amount']) for t in tx),D(0))==D(dashboard['balance']), 'Signed transaction log reconciles to balance')
    check(D(tx[0]['balanceAfter'])==D(dashboard['balance']), 'Latest transaction records resulting balance')
    report=admin.request('/admin/report')
    by_email={c['email']:c for c in report['customers']}
    for email,balance,principal in zip(emails,(D(25000)+expected_interest,D(18000)),(20000,10000)):
        row=by_email[email]
        check(D(row['savingsBalance'])==balance and D(row['activeFdPrincipal'])==principal,'Admin customer summary reconciles')
    check({f['id'] for f in fds}.issubset({entry['deposit']['id'] for entry in report['activeFixedDeposits']}),'Admin sees both active FDs')
    check(D(report['totalSavings'])==sum((D(c['savingsBalance']) for c in report['customers']),D(0)) and D(report['totalFdPrincipal'])==sum((D(c['activeFdPrincipal']) for c in report['customers']),D(0)) and D(report['totalDeposits'])==D(report['totalSavings'])+D(report['totalFdPrincipal']),'Admin totals reconcile (no double counting)')
    if args.process_interest:
        p1=admin.request('/admin/process-interest',{}); p2=admin.request('/admin/process-interest',{})
        if p1['asOf']==p2['asOf'] and p1['conflicts']==p2['conflicts']==0:
            check(p2['accrued']==0 and p2['matured']==0,'Same-day interest re-run does not duplicate processing')
        else:
            print('NOT VERIFIED: date changed or concurrency conflicts occurred; rerun under controlled conditions.')
    else:
        print('NOT RUN: global interest processing (use --process-interest on demo data only).')
    # Create enough transactions to exercise two pages, on a synthetic account only.
    for _ in range(16):
        first.request('/deposit', {'amount':1})
    page1=first.request('/transactions?page=1&pageSize=20')
    page2=first.request('/transactions?page=2&pageSize=20')
    ids1={t['id'] for t in page1['items']}; ids2={t['id'] for t in page2['items']}
    check(page1['total']==21 and page1['totalPages']==2 and len(ids1)==20 and len(ids2)==1 and not ids1.intersection(ids2), 'Complete paginated transaction history')
    other=second.request('/transactions')
    check(other['total']==3 and not (ids1|ids2).intersection(t['id'] for t in other['items']), 'Transaction history isolated by customer')
    stale=Session(args.url)
    stale.login(emails[0],pw[0],'Customer')
    new_pw=strong_password()
    first.request('/change-password', {'currentPassword':'incorrect','newPassword':new_pw}, expected=400)
    first.request('/change-password', {'currentPassword':pw[0],'newPassword':'short'}, expected=400)
    first.request('/change-password', {'currentPassword':pw[0],'newPassword':'NoSpecialChars2026'}, expected=400)
    check(True, 'Weak new passwords rejected (400)')
    first.request('/change-password', {'currentPassword':pw[0],'newPassword':new_pw}, expected=204)
    first.request('/dashboard',expected=401)
    stale.request('/dashboard',expected=401)
    first.request('/login', {'email':emails[0],'password':pw[0]}, expected=401)
    first.login(emails[0],new_pw,'Customer')
    check(True, 'Password change rejects old password and old sessions; new password works')
    first.request('/logout',{},expected=204)
    first.request('/dashboard',expected=401)
    check(True,'Logout invalidates browser session')
    print('\nAcceptance checks completed. New synthetic customers:')
    print(*emails,sep='\n')
    print('Passwords were randomly generated and not retained. Use your own demo accounts for screenshots.')
    print('Not covered by this script: SQL reports, restart persistence and maturity settlement (see docs/acceptance-and-demo.md).')
    return 0
if __name__=='__main__':
    try:
        sys.exit(main())
    except (AssertionError, RuntimeError, urllib.error.URLError, KeyError, ValueError) as exc:
        print('FAIL:',exc,file=sys.stderr)
        sys.exit(1)
