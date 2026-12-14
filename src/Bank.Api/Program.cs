using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Bank.Api.Data;
using Bank.Api.Domain;
using Bank.Api.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// 1. Services (dependency injection)
// ---------------------------------------------------------------------------

var connectionString = builder.Configuration.GetConnectionString("Bank")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Bank.");

builder.Services.AddDbContext<BankDb>(o => o.UseSqlServer(connectionString));
builder.Services.AddScoped<BankService>();
builder.Services.AddSingleton<InterestProcessor>();
builder.Services.AddHostedService<InterestWorker>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<PasswordHasher<Customer>>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "Bank.Session";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        o.ExpireTimeSpan = TimeSpan.FromHours(2);
        o.SlidingExpiration = false;

        // A password change invalidates previously issued cookies without a schema change:
        // the cookie carries a digest of the password hash, compared with the database on each request.
        o.Events.OnValidatePrincipal = async c =>
        {
            var principal = c.Principal;
            var db = c.HttpContext.RequestServices.GetRequiredService<BankDb>();

            if (int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            {
                var hash = await db.Customers.AsNoTracking()
                    .Where(x => x.Id == id)
                    .Select(x => x.PasswordHash)
                    .SingleOrDefaultAsync(c.HttpContext.RequestAborted);

                if (hash is not null && principal!.FindFirstValue("credential-version") == CredentialVersion(hash))
                    return;
            }

            c.RejectPrincipal();
            await c.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        };

        // This is an API: answer 401/403 instead of redirecting to a login page.
        o.Events.OnRedirectToLogin = c =>
        {
            c.Response.StatusCode = 401;
            return Task.CompletedTask;
        };
        o.Events.OnRedirectToAccessDenied = c =>
        {
            c.Response.StatusCode = 403;
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddAntiforgery(o =>
{
    o.HeaderName = "X-CSRF-TOKEN";
    o.Cookie.SameSite = SameSiteMode.Strict;
});

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;

    // 5 password changes per minute per signed-in user.
    o.AddPolicy("password-change", c => RateLimitPartition.GetFixedWindowLimiter(
        c.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    // 10 login attempts per minute per IP address.
    o.AddPolicy("login", c => RateLimitPartition.GetFixedWindowLimiter(
        c.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    // 5 new accounts per 10 minutes per IP address, so the public sign-up form cannot be used to flood the database.
    o.AddPolicy("register", c => RateLimitPartition.GetFixedWindowLimiter(
        c.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
});

var app = builder.Build();

// ---------------------------------------------------------------------------
// 2. Database creation and seeding
//    Demo-only schema provisioning. Use migrations and a separate database principal in production.
//    Retries for about a minute because SQL Server may still be starting in its container.
// ---------------------------------------------------------------------------

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<BankDb>();
    for (int attempt = 0; ; attempt++)
    {
        try
        {
            await db.Database.EnsureCreatedAsync();
            await BankDb.SeedAsync(db, app.Configuration);
            break;
        }
        catch (Microsoft.Data.SqlClient.SqlException) when (attempt < 29)
        {
            await Task.Delay(2000);
        }
    }
}

// ---------------------------------------------------------------------------
// 3. Middleware pipeline
// ---------------------------------------------------------------------------

// Turns exceptions thrown by BankService into HTTP problem responses.
app.Use(async (ctx, next) =>
{
    try
    {
        await next();
    }
    catch (Exception e) when (!ctx.Response.HasStarted)
    {
        var (status, message) = e switch
        {
            AntiforgeryValidationException => (400, "Security token expired. Refresh and retry."),
            ArgumentException => (400, e.Message),
            KeyNotFoundException => (404, e.Message),
            DbUpdateConcurrencyException => (409, "Another transaction changed these records. Refresh and retry."),
            InvalidOperationException when e.Message is "Insufficient savings balance." or "Fixed deposit is already closed."
                => (409, e.Message),
            _ => (500, "Unexpected server error."),
        };

        if (status == 500)
            app.Logger.LogError(e, "Unhandled request error");

        await Results.Problem(detail: message, statusCode: status).ExecuteAsync(ctx);
    }
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// ---------------------------------------------------------------------------
// 4. API endpoints
// ---------------------------------------------------------------------------

var api = app.MapGroup("/api");

api.MapGet("/health", () => Results.Ok(new { status = "ok" }));
api.MapGet("/csrf", (HttpContext ctx, IAntiforgery af) =>
    Results.Ok(new { token = af.GetAndStoreTokens(ctx).RequestToken }));

// Every POST goes through this group, which checks the antiforgery (CSRF) token first.
var writes = api.MapGroup("").AddEndpointFilter(async (ctx, next) =>
{
    await ctx.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(ctx.HttpContext);
    return await next(ctx);
});

// --- Authentication ---

writes.MapPost("/login", async (LoginRequest req, BankDb db, PasswordHasher<Customer> hasher, HttpContext ctx) =>
{
    if (string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password)
        || req.Email.Length > 254 || req.Password.Length > 256)
    {
        return Results.BadRequest(new { detail = "Enter valid credentials." });
    }

    var email = req.Email.Trim().ToLowerInvariant();
    var u = await db.Customers.SingleOrDefaultAsync(x => x.Email == email);
    if (u is null || hasher.VerifyHashedPassword(u, u.PasswordHash, req.Password) == PasswordVerificationResult.Failed)
        return Results.Unauthorized();

    await SignIn(ctx, u);
    return Results.Ok(new { u.Name, u.Role });
}).RequireRateLimiting("login");

// Public self-registration. Always creates a Customer (never an Admin), then signs the new customer in.
writes.MapPost("/register", async (CreateCustomerRequest req, BankDb db, PasswordHasher<Customer> hasher, HttpContext ctx) =>
{
    var (customer, error) = await CreateCustomer(req, db, hasher);
    if (customer is null)
        return error!;

    await SignIn(ctx, customer);
    return Results.Ok(new { customer.Name, customer.Role });
}).RequireRateLimiting("register");

api.MapGet("/me", (ClaimsPrincipal user) =>
    Results.Ok(new { name = user.Identity!.Name, role = user.FindFirstValue(ClaimTypes.Role) }))
    .RequireAuthorization();

writes.MapPost("/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync();
    return Results.NoContent();
}).RequireAuthorization();

// --- Customer endpoints (the account always comes from the signed-in user, never from the request) ---

api.MapGet("/dashboard", (ClaimsPrincipal u, BankService s) => s.Dashboard(UserId(u)))
    .RequireAuthorization(p => p.RequireRole("Customer"));

api.MapGet("/fd-options", () => Interest.Offers())
    .RequireAuthorization(p => p.RequireRole("Customer"));

api.MapGet("/transactions", (int? page, int? pageSize, ClaimsPrincipal u, BankService s) =>
    s.TransactionHistory(UserId(u), page ?? 1, pageSize ?? 20))
    .RequireAuthorization(p => p.RequireRole("Customer"));

var customer = writes.MapGroup("").RequireAuthorization(p => p.RequireRole("Customer"));

customer.MapPost("/change-password", async (ChangePasswordRequest req, ClaimsPrincipal u, BankDb db,
    PasswordHasher<Customer> hasher, HttpContext ctx) =>
{
    if (string.IsNullOrEmpty(req.CurrentPassword) || req.CurrentPassword.Length > 256)
        return Results.BadRequest(new { detail = "Enter your current password." });
    if (!PasswordPolicy.IsValid(req.NewPassword))
        return Results.BadRequest(new { detail = PasswordPolicy.Requirements });
    if (req.NewPassword == req.CurrentPassword)
        return Results.BadRequest(new { detail = "The new password must be different from the current password." });

    var customerId = UserId(u);
    var account = await db.Customers.AsNoTracking().SingleAsync(x => x.Id == customerId, ctx.RequestAborted);
    if (hasher.VerifyHashedPassword(account, account.PasswordHash, req.CurrentPassword) == PasswordVerificationResult.Failed)
        return Results.BadRequest(new { detail = "Current password is incorrect." });

    var oldHash = account.PasswordHash;
    var newHash = hasher.HashPassword(account, req.NewPassword);

    // Conditional update prevents two concurrent password changes overwriting one another.
    var updated = await db.Customers
        .Where(x => x.Id == account.Id && x.PasswordHash == oldHash)
        .ExecuteUpdateAsync(s => s.SetProperty(x => x.PasswordHash, newHash), ctx.RequestAborted);
    if (updated != 1)
        return Results.Conflict(new { detail = "Password was changed in another session. Sign in again." });

    await ctx.SignOutAsync();
    return Results.NoContent();
}).RequireRateLimiting("password-change");

customer.MapPost("/deposit", (AmountRequest r, ClaimsPrincipal u, BankService s) =>
    s.ChangeBalance(UserId(u), r.Amount, deposit: true));

customer.MapPost("/withdraw", (AmountRequest r, ClaimsPrincipal u, BankService s) =>
    s.ChangeBalance(UserId(u), r.Amount, deposit: false));

customer.MapPost("/fds", (OpenRequest r, ClaimsPrincipal u, BankService s) =>
    s.Open(UserId(u), r.Amount, r.TenureMonths));

customer.MapPost("/fds/{id:int}/close", (int id, ClaimsPrincipal u, BankService s) =>
    s.Close(UserId(u), id));

// --- Admin endpoints ---

api.MapGet("/admin/report", (BankService s) => s.AdminReport())
    .RequireAuthorization(p => p.RequireRole("Admin"));

// The admin can also add customers. Neither this nor /register lets the caller choose a role.
writes.MapPost("/admin/customers", async (CreateCustomerRequest req, BankDb db, PasswordHasher<Customer> hasher) =>
{
    var (customer, error) = await CreateCustomer(req, db, hasher);
    if (customer is null)
        return error!;

    return Results.Ok(new { customer.Id, customer.Name, customer.Email, customer.Role });
}).RequireAuthorization(p => p.RequireRole("Admin"));

writes.MapPost("/admin/process-interest", (InterestProcessor processor, CancellationToken ct) =>
    processor.RunAsync(ct))
    .RequireAuthorization(p => p.RequireRole("Admin"));

// Any other URL serves the React app.
app.MapFallbackToFile("index.html");

app.Run();

// ---------------------------------------------------------------------------
// Helpers and request bodies
// ---------------------------------------------------------------------------

string CredentialVersion(string hash) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hash)));

int UserId(ClaimsPrincipal user) => int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

// Issues the session cookie for a customer or admin.
Task SignIn(HttpContext ctx, Customer u)
{
    var identity = new ClaimsIdentity(
        new[]
        {
            new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()),
            new Claim(ClaimTypes.Name, u.Name),
            new Claim(ClaimTypes.Role, u.Role),
            new Claim("credential-version", CredentialVersion(u.PasswordHash)),
        },
        CookieAuthenticationDefaults.AuthenticationScheme);

    return ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
}

// Validates the request and creates a Customer with an empty savings account.
// Used by both /register and /admin/customers. Returns the new customer, or an error response.
async Task<(Customer? Customer, IResult? Error)> CreateCustomer(
    CreateCustomerRequest req, BankDb db, PasswordHasher<Customer> hasher)
{
    var name = req.Name?.Trim();
    var email = req.Email?.Trim().ToLowerInvariant();

    if (string.IsNullOrWhiteSpace(name) || name.Length > 100
        || string.IsNullOrWhiteSpace(email) || email.Length > 254
        || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email))
    {
        return (null, Results.BadRequest(new { detail = "Enter a name and a valid email." }));
    }

    if (!PasswordPolicy.IsValid(req.Password))
        return (null, Results.BadRequest(new { detail = PasswordPolicy.Requirements }));

    if (await db.Customers.AnyAsync(c => c.Email == email))
        return (null, Results.Conflict(new { detail = "This email is already registered." }));

    var customer = new Customer
    {
        Name = name,
        Email = email,
        Role = "Customer",
        Account = new SavingsAccount { Balance = 0m },
    };
    customer.PasswordHash = hasher.HashPassword(customer, req.Password);
    db.Customers.Add(customer);

    try
    {
        await db.SaveChangesAsync();
    }
    catch (DbUpdateException e) when (e.InnerException is Microsoft.Data.SqlClient.SqlException sql
                                      && sql.Number is 2601 or 2627)
    {
        // Unique index on Email caught a duplicate created at the same moment.
        return (null, Results.Conflict(new { detail = "This email is already registered." }));
    }

    return (customer, null);
}

record LoginRequest(string Email, string Password);
record AmountRequest(decimal Amount);
record OpenRequest(decimal Amount, int TenureMonths);
record CreateCustomerRequest(string? Name, string? Email, string? Password);
record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);
