using System.Net;
using System.Threading.RateLimiting;
using Ledenportaal.Api;
using Ledenportaal.Api.Data;
using Ledenportaal.Api.Features;
using Ledenportaal.Api.Security;
using Ledenportaal.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using IPNetwork = System.Net.IPNetwork;

// Free for organisations with less than 1 million dollar revenue a year: https://www.questpdf.com/license/
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
QuestPDF.Settings.UseSystemFonts = false;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.AddServerHeader = false;
    kestrel.Limits.MaxRequestBodySize = 5_000_000;
});

services.Configure<SecurityOptions>(builder.Configuration.GetSection("Security"));
var security = builder.Configuration.GetSection("Security").Get<SecurityOptions>() ?? new();

services.AddDbContext<AppDb>(db => db.UseNpgsql(builder.Configuration.GetConnectionString("Database"),
    // The lists are short, so one query is faster and always consistent.
    npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery)));
services.AddSingleton(TimeProvider.System).AddSingleton<Clock>();
services.AddHttpContextAccessor().AddScoped<CurrentUser>().AddScoped<MemberAccess>().AddScoped<Corrections>().AddScoped<Dossiers>();
services.AddProblemDetails().AddExceptionHandler<DatabaseErrors>();

// ------------------------------------------------------------------- signing in

services.AddIdentityCore<User>(identity =>
{
    identity.User.RequireUniqueEmail = true;
    identity.User.AllowedUserNameCharacters = "";  // the user name is an e-mail address, which is checked as such
    identity.Password.RequiredLength = PasswordRules.MinLength;
    identity.Password.RequiredUniqueChars = 5;
    // Length matters more than mixing kinds of characters.
    identity.Password.RequireDigit = identity.Password.RequireLowercase = false;
    identity.Password.RequireUppercase = identity.Password.RequireNonAlphanumeric = false;
    identity.Lockout.MaxFailedAccessAttempts = 5;
    identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
})
    .AddUserStore<UserStore>()
    .AddSignInManager<AppSignInManager>()
    .AddClaimsPrincipalFactory<AppClaimsFactory>()
    .AddErrorDescriber<DutchErrors>()
    .AddTokenProvider<AuthenticatorTokenProvider<User>>(TokenOptions.DefaultAuthenticatorProvider);

services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies(cookies =>
{
    cookies.ApplicationCookie!.Configure(cookie => Configure(cookie, "ledenportaal", TimeSpan.FromHours(security.SessionHours)));
    cookies.TwoFactorUserIdCookie!.Configure(cookie => Configure(cookie, "ledenportaal-code", TimeSpan.FromMinutes(15)));
    cookies.TwoFactorRememberMeCookie!.Configure(cookie => Configure(cookie, "ledenportaal-device", TimeSpan.FromDays(30)));
});

// How soon a changed password, role or switched-off account ends the sessions that are still open.
services.Configure<SecurityStampValidatorOptions>(stamp => stamp.ValidationInterval = TimeSpan.FromMinutes(1));
services.AddAuthorization(Policies.Configure);

// The keys that protect the cookies. Kept outside the container, so an update doesn't sign everyone out.
var dataProtection = services.AddDataProtection().SetApplicationName("ledenportaal");
if (builder.Configuration["KeysFolder"] is { Length: > 0 } folder) dataProtection.PersistKeysToFileSystem(new DirectoryInfo(folder));

services.AddRateLimiter(limiter =>
{
    limiter.AddPolicy(Policies.LoginAttempts, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = security.LoginAttempts, Window = TimeSpan.FromMinutes(5) }));
    limiter.OnRejected = async (rejected, _) =>
        await TypedResults.Problem("Te veel pogingen. Wacht vijf minuten en probeer het opnieuw.", statusCode: StatusCodes.Status429TooManyRequests)
            .ExecuteAsync(rejected.HttpContext);
});

// The visitor's own address, for the limit above. Only proxies on a private network are believed.
services.Configure<ForwardedHeadersOptions>(forwarded =>
{
    forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    forwarded.ForwardLimit = security.ProxyCount;
    forwarded.KnownProxies.Clear();
    forwarded.KnownIPNetworks.Clear();
    foreach (var network in new[] { "127.0.0.0/8", "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "::1/128", "fc00::/7" })
        forwarded.KnownIPNetworks.Add(IPNetwork.Parse(network));
});

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await Commands.WaitForDatabaseAsync(scope.ServiceProvider, app.Logger);
    if (args is ["reset-login", var email]) return await Commands.ResetLoginAsync(scope.ServiceProvider, email);
    await Commands.CreateFirstAdminAsync(scope.ServiceProvider, app.Configuration, app.Logger);
}

// -------------------------------------------------------------------- requests

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (http, next) =>
{
    http.Response.Headers.CacheControl = "no-store";  // personal data doesn't belong in a cache
    // Another website can send a request with the cookie of someone who is signed in, but it can't add this header.
    if (!HttpMethods.IsGet(http.Request.Method) && !http.Request.Headers.ContainsKey(ApiHeaders.Csrf))
        await Answers.Invalid("Dit verzoek kwam niet uit het ledenportaal.").ExecuteAsync(http);
    else
        await next(http);
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", async (AppDb db) => await db.Database.CanConnectAsync()
    ? Results.Ok() : Results.StatusCode(StatusCodes.Status503ServiceUnavailable)).AllowAnonymous();

var api = app.MapGroup("/api").AddEndpointFilter(Requests.CleanAndValidate);
api.MapAuth();
api.MapUsers();
api.MapLookups();
api.MapMembers();
api.MapGroups();
api.MapTests();
api.MapCompetitions();
api.MapCoaching();
api.MapReports();
api.MapImport();
api.MapPrivacy();
api.MapAudit();

await app.RunAsync();
return 0;

void Configure(CookieAuthenticationOptions options, string name, TimeSpan validFor)
{
    // "__Host-" makes the browser refuse the cookie if it isn't secure or if another site on the domain tries to set it.
    options.Cookie.Name = security.Https ? "__Host-" + name : name;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = security.Https ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    options.ExpireTimeSpan = validFor;
    options.SlidingExpiration = name == "ledenportaal";
    options.Events.OnRedirectToLogin = context => Refuse(context, StatusCodes.Status401Unauthorized, "Je bent niet ingelogd.");
    options.Events.OnRedirectToAccessDenied = context => Refuse(context, StatusCodes.Status403Forbidden, "Je hebt geen toegang tot dit onderdeel.");
}

static Task Refuse(RedirectContext<CookieAuthenticationOptions> context, int status, string message) =>
    TypedResults.Problem(message, statusCode: status).ExecuteAsync(context.HttpContext);
