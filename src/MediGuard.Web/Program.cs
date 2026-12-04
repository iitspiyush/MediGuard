using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using MediGuard.Application;
using MediGuard.Application.Reviews;
using MediGuard.Detection;
using MediGuard.Infrastructure;
using MediGuard.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

// "import-nrces <folder>" loads the NRCeS reference package and exits instead of serving.
var importCommand = NrcesImportCommand.Parse(args);
var builder = WebApplication.CreateBuilder(importCommand is null ? args : []);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication(
    builder.Configuration.GetSection(DetectionOptions.SectionName).Get<DetectionOptions>() ?? new DetectionOptions());
builder.Services.AddMediGuardSecurity();

builder.Services.AddSingleton<ReviewQueueSignal>();
builder.Services.AddSingleton<IReviewQueue>(provider => provider.GetRequiredService<ReviewQueueSignal>());
builder.Services.AddHostedService<CatalogueReviewWorker>();

builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

// Password guessing is limited per account by lockout; this also limits it per client address.
var signInAttemptsPerMinute = builder.Configuration.GetValue("Security:SignInAttemptsPerMinute", 10);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(RateLimits.SignIn, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = signInAttemptsPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services
    .AddControllersWithViews(options =>
    {
        options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
        options.Filters.Add(new ForbiddenExceptionFilter());
    })
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();

var app = builder.Build();

if (importCommand is not null)
    return await importCommand.RunAsync(app.Services, app.Configuration);

await DatabaseSeeder.SeedAsync(app.Services, app.Configuration, app.Environment, app.Logger);

if (!app.Environment.IsDevelopment())
    app.UseHsts();

// Unhandled errors: API clients get RFC 7807 problem details, browsers the error page.
app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseExceptionHandler());
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api"),
    branch =>
    {
        branch.UseExceptionHandler("/Home/Error");
        branch.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");
    });

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.XContentTypeOptions = "nosniff";
    headers.XFrameOptions = "DENY";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    // Scripts only from this site (no inline script); inline style attributes are allowed for
    // the signal bars, and data: images for Bootstrap's form icons.
    headers.ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; " +
        "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    await next();
});

app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous().DisableRateLimiting();
app.MapStaticAssets().AllowAnonymous();
app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
return 0;

// Exposed for WebApplicationFactory in integration tests.
public partial class Program;
