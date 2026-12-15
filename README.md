# Digital Savings & Fixed Deposit Portal

A demonstration banking application for managing savings and fixed deposits. Built for a pre-onboarding technical assessment using ASP.NET Core 10, Entity Framework Core 10, React/TypeScript, SQL Server 2022 and xUnit. All balances are simulated; there is no real money movement or payment integration. Use synthetic customer identities for demonstrations and screenshots.

## Demo video
[Watch the 3-minute demo](https://drive.google.com/file/d/19SaARHDtZlRpppLea8e945MsKpHvNisB/view?usp=sharing)

## Live demo
http://3.7.52.34 (hosted on AWS EC2, Mumbai). Click **Create an account** on the sign-in page to register your own customer account and try it out. The site uses plain HTTP, so use a made-up name, email and password, not ones you use elsewhere.

> **Note:** To save AWS credits, the EC2 instance may be stopped when not in use, so the link may not load. If it's down, please contact me and I'll start it. It takes about 3 minutes and the link stays the same. You can also run the app locally with Docker using the steps below.

## Features

- Customer authentication, savings balance and recent transaction history.
- Deposits and withdrawals with positive-amount validation and insufficient-funds checks.
- Fixed deposits with server-controlled interest rates, maturity dates and early closure.
- Full customer transaction history, paginated on the server.
- Customer password change on its own page, with current-password verification, a password policy (12–256 characters with uppercase, lowercase, number and special character) and revocation of older authentication cookies.
- Public sign-up: anyone can create their own customer account (never an admin) with a zero opening balance.
- Show/hide button on every password field, so users can check what they typed.
- Administrator customer onboarding, customer and FD listings, and deposit totals.
- Automatic interest processing on startup and hourly by default, with the manual administrator trigger retained.
- SQL reporting queries and automated unit tests.

## Architecture

```mermaid
flowchart TD
    B[Browser] -->|HTTP port 80 on the Elastic IP| A[ASP.NET Core API + React static UI]
    A --> S[BankService and interest rules]
    S --> E[Entity Framework Core]
    E --> D[(SQL Server 2022)]
```

The API is a small layered monolith. A single relational database and EF Core SaveChanges keep related money-moving writes atomic. SQL rowversion columns detect conflicting updates. React and the API are served from the same origin in deployment. The database is not published to the internet.

See [architecture decisions](docs/architecture.md) for alternatives, security and limitations.

### Code layout

| Path | Contents |
|---|---|
| `src/Bank.Api/Program.cs` | Service registration, authentication, middleware and API endpoints |
| `src/Bank.Api/Services/BankService.cs` | Banking rules: deposits, withdrawals, FDs, interest processing, admin report |
| `src/Bank.Api/Services/InterestWorker.cs` | Hourly background job and the shared interest-processing gate |
| `src/Bank.Api/Domain/Models.cs` | Entities and the `Interest` rate and calculation rules |
| `src/Bank.Api/Data/BankDb.cs` | EF Core model, constraints, indexes and demo seeding |
| `src/web/src/App.tsx` | Session state and API actions |
| `src/web/src/components/` | `LoginForm`, `RegisterForm` (sign-up), `PasswordInput` (password box with Show/Hide), `customer/` dashboard panels and change-password page, `admin/` panel |
| `src/web/src/api.ts`, `types.ts`, `format.ts` | API helper with CSRF, response types, currency formatting |
| `src/Bank.Api/Domain/PasswordPolicy.cs` | Rules for new passwords |
| `tests/Bank.Tests/` | `InterestTests` (calculations), `BankServiceTests` (service behaviour), `PasswordPolicyTests` |

## Business rules (illustrative)

| Tenure | Annual rate |
|---|---:|
| 3 months | 4% |
| 6 months | 5% |
| 12 months | 6% |
| 24 months | 6.5% |

Amounts are INR, stored using decimal precision. Simple interest = principal × annual rate / 100 × elapsed calendar days / 365, rounded to two decimal places. Dates are UTC, maturity uses AddMonths, and interest stops at maturity. Early closure reduces the annual rate by one percentage point (not the principal). At settlement, principal and earned interest return to savings. Total deposits = savings + active FD principal, excluding unpaid accrued interest. Rates and policies are demo assumptions, not bank offers.

## Build and unit tests

Requirements: .NET 10 SDK, Node.js 22 (with npm), Git, and Docker Compose for the deployed application.

```bash
dotnet restore
dotnet build
dotnet test
cd src/web
npm ci
npm run build
cd ../..
```

The committed solution already references the API and test projects. The Vite dev server proxies `/api` to port 5080; running the frontend alone does not provide a database or backend.

## Run on a compatible Linux x86-64 Docker host

```bash
cp .env.example .env
# Replace all three placeholders with distinct strong passwords (12+ characters).
chmod 600 .env
docker compose up --build -d
docker compose ps
curl -i http://127.0.0.1:8080/api/health
```

Use `sudo` before Docker commands if your account requires it. The first startup creates the schema and seed accounts. Changing environment passwords afterwards does not rotate existing database user passwords. Never commit `.env` or private keys. Do not use `docker compose down -v` unless intentionally deleting all demo data.

Login with `admin@example.com` or `customer@example.com` and the respective password configured at startup. New users can click **Create an account** on the sign-in page to register themselves as customers, and the admin can also create customers. Every new customer starts with a zero balance.

SQL Server Linux containers require a supported x86-64 Linux host; the AWS deployment avoids Apple Silicon emulation. For API-only development against an authorised reachable SQL Server, set `ConnectionStrings__Bank`, `Demo__CustomerPassword`, and `Demo__AdminPassword`, then run `dotnet run --project src/Bank.Api --urls http://localhost:5080` and `npm run dev` inside `src/web`.

## AWS deployment and access

Deployed on AWS EC2 in Mumbai (ap-south-1), Ubuntu 24.04 LTS, x86-64 m7i-flex.large (2 vCPUs, 8 GiB RAM). The reason for Mumbai is proximity to the assumed Indian users; this does not establish regulatory compliance. The app and SQL Server run in two Docker containers on one EC2 host, with a persistent SQL volume. Install Docker Engine and Compose from the official Ubuntu repository.

The app is public at **http://3.7.52.34**:

- An **Elastic IP** keeps the address the same when the instance is stopped and started.
- `compose.yaml` publishes the app's port 8080 on the host's port 80 (`'80:8080'`), and also on `127.0.0.1:8080` for local checks on the server.
- The **security group** allows HTTP (80) from anywhere and SSH (22) from the operator's IP only. Ports 8080 and 1433 are not opened, so SQL Server is reachable only by the app container.

To update the server, copy the latest commit from the Mac and rebuild:

```bash
git archive --format=tar.gz -o /tmp/portal.tar.gz HEAD
scp -i /path/to/key.pem /tmp/portal.tar.gz ubuntu@3.7.52.34:~
```

Then on the server: `cd ~/savings-fd-portal`, `tar -xzf ~/portal.tar.gz` and `sudo docker compose up -d --build`. The `.env` file and the database volume are kept.

**Optional SSH tunnel.** The tunnel is no longer needed to use the app. It is still useful for running `scripts/acceptance_test.py`, which only targets `localhost:8080`:

```bash
ssh -o IdentitiesOnly=yes -o ServerAliveInterval=60 -N \
  -i /path/to/key.pem -L 8080:127.0.0.1:8080 ubuntu@3.7.52.34
```

The public site uses plain HTTP with no TLS, so passwords and session cookies are not encrypted in transit. This is acceptable only for a short-lived demo with synthetic data. A real deployment would add HTTPS (for example a reverse proxy with a certificate), secure-only cookies and a domain name. Stop EC2 when the evaluation is over; an Elastic IP attached to a stopped instance and the EBS storage still cost a little. SQL Server Developer Edition is for development/testing only.

## API summary

| Method | Route | Access |
|---|---|---|
| GET | `/api/health`, `/api/csrf` | Anonymous |
| POST | `/api/login` | Anonymous, rate-limited |
| POST | `/api/register` | Anonymous, rate-limited; always creates a Customer |
| GET | `/api/me` | Signed in |
| POST | `/api/logout` | Signed in |
| GET | `/api/dashboard`, `/api/fd-options`, `/api/transactions?page=1&pageSize=20` | Customer |
| POST | `/api/change-password` | Customer, rate-limited |
| POST | `/api/deposit`, `/api/withdraw`, `/api/fds` | Customer |
| POST | `/api/fds/{id}/close` | Owning customer |
| GET | `/api/admin/report` | Administrator |
| POST | `/api/admin/customers`, `/api/admin/process-interest` | Administrator |

All POST requests require an antiforgery token obtained via `/api/csrf`. Authentication uses an HTTP-only cookie and framework password hashing. Customer IDs are derived from authenticated claims, not client-supplied account IDs.

## Database and reports

`sql/schema.sql` is a reference schema for a fresh database; normal demo startup uses EF Core EnsureCreated. Do not run the schema on an existing database. `sql/reports.sql` contains maturity value, interest accrual and customer-wise deposit summary queries. `sql/verify_demo.sql` contains read-only reconciliation checks for the demo database.

## Testing and demonstration

Recorded verification (7 December 2026 UTC; application revision `1c6b0b1`): 14/14 xUnit tests passed, the React production build succeeded, and the updated Docker deployment on AWS EC2 Mumbai returned HTTP 200 from `/api/health`. All checks executed by the acceptance script passed, including password change and older-session rejection, customer isolation, CSRF, FD calculations, pagination, and same-day interest reprocessing. The worker completed an automatic startup run. All three SQL reports executed; balance and FD reconciliation queries returned zero discrepancies. Independent SQL calculations matched non-zero stored interest. Both containers were restarted, and customer balances and aggregate deposits were unchanged. See the acceptance guide for the recorded scope and remaining verification limits.

The unit tests now number 33: 14 interest and validation tests, 8 BankService tests (deposit/withdrawal, overdraft rejection, FD opening, early closure, maturity settlement paid once, accrual before maturity and FD ownership) and 11 password policy tests. Run them with `dotnet test`.

Run `python3 scripts/acceptance_test.py --process-interest` against the running demo through the SSH tunnel (or on the server itself). It creates three synthetic customers (one through self-registration) and exercises authentication, authorization, CSRF, balance checks, transaction logs, FD calculations, early closure and admin reports. The script also checks password changes, session revocation, backend rates and transaction pagination. The optional interest flag processes all active demo FDs; do not use real customer data. See [acceptance and demo guide](docs/acceptance-and-demo.md) for SQL checks, persistence and remaining tests. The recorded run passed; repeating it creates more synthetic customers.

## Limitations

This is not production banking software. It lacks KYC, MFA, forgot-password and mandatory initial password rotation flows, a durable ledger with request idempotency keys, backup/restore testing, EF migrations, managed secrets and least-privilege database access. Automatic interest processing is in-process, not a durable external job. The demo uses a single server, a privileged SQL login and plain HTTP; a public production service would require TLS, hardened cookie configuration, monitoring, high availability, disaster recovery and regulatory review. Session cookies may become invalid after the app container is recreated. Unit tests use EF Core's in-memory provider, so they do not replace SQL-backed concurrency tests.

## Interest processing and presentation

The worker runs once on startup and every 3600 seconds by default, only while the app is running. The same scoped service is called by the manual admin endpoint; a singleton semaphore serialises both triggers within one process. SQL rowversion remains the database-level protection against concurrent financial updates. Interest is recalculated from elapsed UTC days, so a restart catches up; there is no extra interest for running more often. Optional `.env` settings: `INTEREST_ENABLED=false` disables automatic runs; `INTEREST_INTERVAL_SECONDS=10` permits a short demo interval (restore 3600 afterwards). Recreate the app with `docker compose up -d` after changing these settings. Do not delete the database volume.

To present, start EC2 and open http://3.7.52.34 (the Elastic IP does not change). The live link (http://3.7.52.34) is hosted on AWS EC2 and depends on AWS credit availability, so the instance may be stopped at times to save cost. If the link is not loading, please contact me and I will start it, or refer to the demo video.

Password changes update the stored hash; the original seed password in `.env` is not rewritten and no longer authenticates that customer. Cookie validation compares a credential-version digest to the current database hash on authenticated requests; the extra lookup is a deliberate simplicity/security trade-off for this small demo. Already executing requests may finish.
