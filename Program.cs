using System.Globalization;
using Microsoft.AspNetCore.Localization;
using System.Threading.RateLimiting;
using HairFlow.Data;
using HairFlow.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddDbContext<HairFlowContext>(options =>
{
    var connection = builder.Configuration.GetConnectionString("HairFlow");
    if (string.IsNullOrWhiteSpace(connection)) throw new DatabaseUnavailableException();
    options.UseMySql(connection, new MariaDbServerVersion(new Version(10, 4, 32)), mysql => mysql.CommandTimeout(15));
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PasswordVerifier>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<RegistrationService>();
builder.Services.AddScoped<ManagementAccess>();
builder.Services.AddScoped<InventoryAccessService>();
builder.Services.AddScoped<InventoryMovementService>();
builder.Services.AddScoped<CatalogService>();
builder.Services.AddScoped<AvailabilityService>();
builder.Services.AddScoped<LogicalDeletionService>();
builder.Services.AddScoped<ReservationService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<StatisticsService>();
builder.Services.AddScoped<PaymentReceiptService>();
builder.Services.Configure<PaymentSmtpOptions>(builder.Configuration.GetSection(PaymentSmtpOptions.SectionName));
builder.Services.AddScoped<IPaymentEmailTransport, SmtpPaymentEmailTransport>();
builder.Services.AddScoped<PaymentEmailService>();
builder.Services.AddScoped<ResourceAccessService>();
builder.Services.AddScoped<SessionEvents>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Denied";
    options.Cookie.Name = "__Host-HairFlow.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;
    options.EventsType = typeof(SessionEvents);
});
builder.Services.AddAntiforgery(o => { o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.Name = "__Host-HairFlow.Antiforgery"; });
builder.Services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
var app = builder.Build();
app.UseExceptionHandler("/Home/Error");
if (!app.Environment.IsDevelopment()) app.UseHsts();
var formCulture = (CultureInfo)CultureInfo.GetCultureInfo("es-BO").Clone();
formCulture.NumberFormat.NumberDecimalSeparator = ".";
formCulture.NumberFormat.NumberGroupSeparator = ",";
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(formCulture),
    SupportedCultures = [formCulture], SupportedUICultures = [formCulture], RequestCultureProviders = []
});
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
// Nunca mostrar detalles de conexión, SQL, credenciales ni excepciones al navegador.
app.Use(async (context, next) =>
{
    try { await next(); }
    catch (Exception ex) when (DatabaseErrors.IsDataFailure(ex))
    {
        if (context.Response.HasStarted) throw;
        context.Response.Clear();
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        context.Response.Headers["Retry-After"] = "30";
        context.Response.StatusCode = 503;
        context.Response.ContentType = "text/plain; charset=utf-8";
        await context.Response.WriteAsync("El servicio de datos no está disponible. Inténtalo más tarde.");
    }
});
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; style-src 'self' 'unsafe-inline'; script-src 'self'; img-src 'self' data: https://tile.openstreetmap.org https://*.tile.openstreetmap.org; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    context.Response.Headers.CacheControl = "no-store";
    await next();
});
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();
