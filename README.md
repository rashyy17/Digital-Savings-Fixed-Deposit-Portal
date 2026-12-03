# Digital Savings & Fixed Deposit Portal
A demo banking application: ASP.NET Core 10, EF Core 10, SQL Server, React/TypeScript, xUnit. No real funds or payment rails.

## Setup
Extract into your existing Git repository. Add the projects to your existing .NET 10 solution:

```bash
dotnet sln add src/Bank.Api/Bank.Api.csproj tests/Bank.Tests/Bank.Tests.csproj
printf '\n.env\n' >> .gitignore
dotnet restore
dotnet build
dotnet test
```

For the frontend, `cd src/web && npm install && npm run build`. Commit the generated package-lock.json. For development, run `npm run dev` (Vite proxies API calls to port 5080).

## SQL Server and running locally
SQL Server Linux images officially support x86-64 Linux hosts only, not Apple Silicon emulation. Use the EC2 deployment below on Apple Silicon, then optionally use SSH tunnelling for local development. On a compatible x86-64 Linux Docker host:

```bash
cp .env.example .env
# Replace all three example secrets with distinct strong values (12+ characters).
chmod 600 .env
docker compose up --build -d
docker compose logs -f app
```

Open http://localhost:8080. The database is private to the Docker network and persistent. Sign in as `customer@example.com` or `admin@example.com` using the corresponding password you set. New accounts begin at zero. On first startup the app creates the demo schema and seed users; changing environment passwords after seeding does not rotate existing users. Do not delete the SQL volume unless you deliberately want to lose the demo data.

For local API development against a reachable SQL Server database, set `ConnectionStrings__Bank`, `Demo__CustomerPassword`, and `Demo__AdminPassword` as environment variables, then run `dotnet run --project src/Bank.Api --urls http://localhost:5080`. For development with a remote SQL instance, use an authorised encrypted connection or SSH tunnel; never expose port 1433 to the internet.

## AWS deployment (one service: EC2)
Launch Ubuntu x86-64 EC2 (e.g. t3.medium or t3.large, 4 GB RAM minimum recommended for this demo, 30 GB EBS). Choose x86, not Graviton. Restrict inbound SSH 22 to your IP; no other inbound ports are needed for the private demo. Install Docker Engine and the Docker Compose plugin using official instructions (https://docs.docker.com/engine/install/ubuntu/). Copy your project to EC2 with `scp` or clone a private Git repository, then run the commands above on EC2. The demo binds HTTP to loopback only.

On your Mac (replace placeholders):

```bash
ssh -i /path/to/key.pem -L 8080:127.0.0.1:8080 ubuntu@EC2_PUBLIC_IP
```

Keep the SSH session open and visit http://localhost:8080. This verifies AWS deployment via encrypted SSH tunnel without exposing credentials over public HTTP. If reviewers require a public URL, configure a domain and HTTPS reverse proxy, set cookie SecurePolicy.Always, restrict access, and then publish port 443. Do not expose the demo directly over plaintext HTTP. SQL Server Developer Edition is licensed for development/testing only. EC2 incurs charges; stop or terminate the instance after assessment (EBS and other resources may still incur charges).

## Demo checklist
1. Sign in as customer. Deposit 20,000; withdraw 1,000; attempt to withdraw 50,000 (reject).
2. Open 10,000 FD for 12 months; savings is 9,000, active FD principal 10,000. Review maturity date, 6% annual rate and projected payout.
3. Sign out, sign in as admin. Verify totals (19,000 excluding interest) and active FD. Run Process interest twice. Same-day interest is zero and repeat runs should not duplicate payments.
4. Sign back in as customer. Close the FD. If same day, payout is principal only; savings becomes 19,000. Verify transaction log and FD status. A later early closure earns interest at 5% (6% minus 1 percentage point).
5. Sign in as admin again and verify 0 active FD principal. Review SQL scripts and xUnit test output. Demonstrate future maturity with controlled test dates in unit tests; do not edit live balances to fake results.

## API
GET `/api/health`, `/api/csrf`, `/api/me`, `/api/dashboard`, `/api/admin/report`. POST `/api/login`, `/api/logout`, `/api/deposit`, `/api/withdraw`, `/api/fds`, `/api/fds/{id}/close`, `/api/admin/process-interest`. POST requests require an antiforgery token obtained from GET `/api/csrf`; login uses cookie authentication. Roles and account ownership are checked server-side. See `docs/architecture.md` for choices and limitations.

### Admin customer onboarding

An authenticated administrator can create additional demo customers from the admin panel (`POST /api/admin/customers`). The backend fixes the role to Customer, hashes the initial password, validates email and password, rejects duplicate emails, and inserts the user and zero-balance savings account together. No public registration, KYC or password-reset workflow is provided. Existing SQL Server volumes are preserved.
