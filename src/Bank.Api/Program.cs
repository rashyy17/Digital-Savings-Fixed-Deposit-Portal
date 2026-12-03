using System.Security.Claims;
using System.Threading.RateLimiting;
using Bank.Api.Data;
using Bank.Api.Domain;
using Bank.Api.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder=WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<BankDb>(o=>o.UseSqlServer(builder.Configuration.GetConnectionString("Bank") ?? throw new InvalidOperationException("Set ConnectionStrings__Bank.")));
builder.Services.AddScoped<BankService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<PasswordHasher<Customer>>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o=>{
    o.Cookie.Name="Bank.Session";o.Cookie.HttpOnly=true;o.Cookie.SameSite=SameSiteMode.Strict;o.Cookie.SecurePolicy=CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan=TimeSpan.FromHours(2);o.SlidingExpiration=false;
    o.Events.OnRedirectToLogin=c=>{c.Response.StatusCode=401;return Task.CompletedTask;};
    o.Events.OnRedirectToAccessDenied=c=>{c.Response.StatusCode=403;return Task.CompletedTask;};
});
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery(o=>{o.HeaderName="X-CSRF-TOKEN";o.Cookie.SameSite=SameSiteMode.Strict;});
builder.Services.AddRateLimiter(o=>{
    o.RejectionStatusCode=429;
    o.AddPolicy("login",c=>RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"unknown",_=>new FixedWindowRateLimiterOptions{PermitLimit=10,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));
});
var app=builder.Build();
// Demo-only schema provisioning. Use migrations and a separate database principal in production.
using(var scope=app.Services.CreateScope()) {
    var db=scope.ServiceProvider.GetRequiredService<BankDb>();
    for(int attempt=0;;attempt++) {
        try {await db.Database.EnsureCreatedAsync();await BankDb.SeedAsync(db,app.Configuration);break;}
        catch(Microsoft.Data.SqlClient.SqlException) when(attempt<29){await Task.Delay(2000);}
    }
}
app.Use(async (ctx,next)=>{
    try {await next();}
    catch(Exception e) when(!ctx.Response.HasStarted) {
        var (status,message)=e switch {
            AntiforgeryValidationException => (400,"Security token expired. Refresh and retry."),
            ArgumentException => (400,e.Message),
            KeyNotFoundException => (404,e.Message),
            DbUpdateConcurrencyException => (409,"Another transaction changed these records. Refresh and retry."),
            InvalidOperationException when e.Message is "Insufficient savings balance." or "Fixed deposit is already closed." => (409,e.Message),
            _ => (500,"Unexpected server error.")
        };
        if(status==500) app.Logger.LogError(e,"Unhandled request error");
        await Results.Problem(detail:message,statusCode:status).ExecuteAsync(ctx);
    }
});
app.UseDefaultFiles();app.UseStaticFiles();
app.UseAuthentication();app.UseAuthorization();app.UseRateLimiter();
var api=app.MapGroup("/api");
api.MapGet("/health",()=>Results.Ok(new{status="ok"}));
api.MapGet("/csrf",(HttpContext ctx,IAntiforgery af)=>Results.Ok(new{token=af.GetAndStoreTokens(ctx).RequestToken}));
var writes=api.MapGroup("").AddEndpointFilter(async (ctx,next)=>{
    await ctx.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(ctx.HttpContext);
    return await next(ctx);
});
writes.MapPost("/login",async (LoginRequest req,BankDb db,PasswordHasher<Customer> hasher,HttpContext ctx)=>{
    if(string.IsNullOrWhiteSpace(req.Email)||string.IsNullOrWhiteSpace(req.Password)||req.Email.Length>254||req.Password.Length>256) return Results.BadRequest(new{detail="Enter valid credentials."});
    var email=req.Email.Trim().ToLowerInvariant();var u=await db.Customers.SingleOrDefaultAsync(x=>x.Email==email);
    if(u is null||hasher.VerifyHashedPassword(u,u.PasswordHash,req.Password)==PasswordVerificationResult.Failed) return Results.Unauthorized();
    var identity=new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,u.Id.ToString()),new Claim(ClaimTypes.Name,u.Name),new Claim(ClaimTypes.Role,u.Role)},CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,new ClaimsPrincipal(identity));
    return Results.Ok(new{u.Name,u.Role});
}).RequireRateLimiting("login");
api.MapGet("/me",(ClaimsPrincipal user)=>Results.Ok(new{name=user.Identity!.Name,role=user.FindFirstValue(ClaimTypes.Role)})).RequireAuthorization();
writes.MapPost("/logout",async(HttpContext ctx)=>{await ctx.SignOutAsync();return Results.NoContent();}).RequireAuthorization();
int UserId(ClaimsPrincipal user)=>int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
api.MapGet("/dashboard",(ClaimsPrincipal u,BankService s)=>s.Dashboard(UserId(u))).RequireAuthorization(p=>p.RequireRole("Customer"));
var customer=writes.MapGroup("").RequireAuthorization(p=>p.RequireRole("Customer"));
customer.MapPost("/deposit",(AmountRequest r,ClaimsPrincipal u,BankService s)=>s.ChangeBalance(UserId(u),r.Amount,true));
customer.MapPost("/withdraw",(AmountRequest r,ClaimsPrincipal u,BankService s)=>s.ChangeBalance(UserId(u),r.Amount,false));
customer.MapPost("/fds",(OpenRequest r,ClaimsPrincipal u,BankService s)=>s.Open(UserId(u),r.Amount,r.TenureMonths));
customer.MapPost("/fds/{id:int}/close",(int id,ClaimsPrincipal u,BankService s)=>s.Close(UserId(u),id));
api.MapGet("/admin/report",(BankService s)=>s.AdminReport()).RequireAuthorization(p=>p.RequireRole("Admin"));
writes.MapPost("/admin/process-interest",(BankService s)=>s.ProcessInterest()).RequireAuthorization(p=>p.RequireRole("Admin"));
app.MapFallbackToFile("index.html");
app.Run();
record LoginRequest(string Email,string Password);
record AmountRequest(decimal Amount);
record OpenRequest(decimal Amount,int TenureMonths);
