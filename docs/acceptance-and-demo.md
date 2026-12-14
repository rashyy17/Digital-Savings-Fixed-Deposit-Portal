# Acceptance and demonstration guide

## Evidence already recorded

Verified on 7 December 2026 UTC, application revision `1c6b0b1`:

| Check | Recorded result |
|---|---|
| ASP.NET Core build | Passed |
| xUnit | 14 passed; 0 failed; 0 skipped |
| React TypeScript production build | Passed |
| AWS EC2 Mumbai deployment | Both containers running; API HTTP 200 |
| Automatic interest processing | Startup worker completed successfully |
| Acceptance script | All executed checks passed |
| SQL reporting | All three required reports executed |
| Financial reconciliation | Both discrepancy queries returned zero rows |
| Non-zero accrual | Stored interest matched independent SQL calculations (65.75 and 0.66 INR) |
| Restart persistence | Both containers restarted; all listed balances and totals remained unchanged |
| Maturity settlement | Isolated database and temporary app container on AWS: a synthetic overdue FD (INR 10,000, 6%, 365 days) settled once with INR 600 interest, INR 10,600 payout, status Matured and exactly one maturity transaction; reprocessing paid nothing more. The demo database was not modified. |

Acceptance coverage includes authentication, role restrictions, customer isolation, duplicate email, CSRF, invalid amounts, insufficient funds, backend FD rates, maturity value calculation, early closure, repeat closure rejection, ledger reconciliation, admin totals, pagination, password change, old-session rejection and same-day interest reprocessing.

The restart check does not establish backup/restore or container replacement recovery. Maturity settlement was verified separately in an isolated database (see the table). Concurrent financial requests have not been verified with a dedicated integration stress test. These are distinct from the calculation unit tests.

## Run automated acceptance checks
The script only targets `localhost:8080`, so it does not use the public address. With the EC2 instance running, open the SSH tunnel to 3.7.52.34 (see the README), then on the Mac, from the repo root:

```bash
python3 scripts/acceptance_test.py --process-interest
```

The script asks for YES and prompts privately for the existing administrator password. It creates three QA customers (two by the admin, one through self-registration) with random passwords and synthetic transactions. It does not retain these passwords, reset the database, or change your existing users. The global interest trigger may update or settle any existing active demo FD. Do not run it against actual customer data. Avoid concurrent browser transactions while testing. Sign-up is limited to 5 accounts per 10 minutes per IP, and each run registers 3, so wait 10 minutes between runs or the second run stops with HTTP 429.

The enhanced test creates 16 additional INR 1 deposits. Its two QA customers therefore add 43,016 INR savings plus 30,000 INR active FD principal = 73,016 INR total, assuming the extra early-closed FD earns zero on the same UTC day. Other customers are included in the global report. The script prints failures and exits nonzero if an assertion fails. Run it once to avoid accumulating unnecessary accounts; a failed run can leave partial synthetic data.

## Execute the SQL reports
On EC2, in the deployed project directory, run the original report file and the additional reconciliation checks. If you have not uploaded the additional SQL file, transfer it first. These commands use the existing DB password from the container environment without printing it.

```bash
sudo docker compose exec -T db bash -lc 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -d SavingsPortal -b' < sql/reports.sql
sudo docker compose exec -T db bash -lc 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -C -d SavingsPortal -b' < sql/verify_demo.sql
```

Check the three reporting result sets. The two discrepancy queries in verify_demo.sql should return zero rows; compare the totals with the admin dashboard when no other activity is occurring. Do not share secrets, real user data or password hashes. If sqlcmd is absent, inspect the image for its installed client path; do not expose SQL Server publicly.

## Persistence check
Record the admin totals or a known customer balance. On EC2:

```bash
sudo docker compose restart app
sudo docker compose ps
curl -i http://127.0.0.1:8080/api/health
```

Log in again if needed and compare records. To verify DB persistence across a database restart, repeat the comparison after `sudo docker compose restart db` and restart app if necessary. Allow services to finish startup. Never use `down -v`.

## Seven-minute demo
1. 0:00–0:45 — explain the business scope and synthetic funds; show GitHub README and architecture.
2. 0:45–2:00 — click Create an account and register a new customer (or log in as an existing one), deposit 20,000, withdraw 1,000, show invalid withdrawal rejection. Account for any pre-existing balance.
3. 2:00–3:15 — open 10,000 FD for 12 months; show the 6% server rate, UTC maturity date, projected payout, savings reduction and transaction log.
4. 3:15–4:00 — show second customer login in an independent browser session; demonstrate that the accounts differ.
5. 4:00–5:00 — admin: customer report, active FDs, total deposits, add customer and process interest twice. Use synthetic data only.
6. 5:00–6:00 — show SQL reports and reconciliation; show the latest unit test count and acceptance output if run.
7. 6:00–7:00 — show EC2 Mumbai, docker compose ps and health endpoint; open http://3.7.52.34 to show the public site; explain the security group (HTTP open, SSH restricted), private database, plain HTTP and production limitations.

The live URL is http://3.7.52.34 while the instance is running. Do not expose passwords, SSH keys, password hashes or AWS account details during recording. A same-day closure earns zero and does not demonstrate a non-zero premature penalty. The unit tests demonstrate that calculation. Non-zero interest accrual has been verified against SQL. Maturity settlement was verified in an isolated database; concurrent transaction integration stress testing remains unverified. Do not edit the live database to simulate these scenarios.

## Submission checklist
- Verify remote main matches local HEAD and the repository opens publicly if company rules permit.
- Inspect Git history and GitHub security/secret scanning; rotate any secret ever exposed.
- Run acceptance tests and read-only SQL checks, record actual results.
- Verify persistence and capture non-sensitive screenshots.
- Submit GitHub link, live URL, architecture note, test evidence and demo as requested.

## Enhancement verification

The acceptance script additionally creates 16 small synthetic deposits, verifies two history pages and customer isolation, checks the backend rate options, submits a tampered rate, and changes one QA customer's password. Verify the worker separately: `sudo docker compose logs --tail=80 app` should show an automatic processing summary after startup. For a short demo, set `INTEREST_INTERVAL_SECONDS=10` in `.env`, recreate the app, and observe multiple summaries; restore the default afterward. Logs are evidence of scheduling, not proof of non-zero interest or maturity settlement. The scheduler may update pre-existing demo FDs automatically. Never use real customer data.
