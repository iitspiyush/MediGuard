using System.Text.Json.Serialization;
using MediGuard.Application;
using MediGuard.Application.Reviews;
using MediGuard.Detection;
using MediGuard.Infrastructure;
using MediGuard.Web.Infrastructure;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApplication(
    builder.Configuration.GetSection(DetectionOptions.SectionName).Get<DetectionOptions>() ?? new DetectionOptions());
builder.Services.AddMediGuardSecurity();

builder.Services.AddSingleton<ReviewQueueSignal>();
builder.Services.AddSingleton<IReviewQueue>(provider => provider.GetRequiredService<ReviewQueueSignal>());
builder.Services.AddHostedService<CatalogueReviewWorker>();

builder.Services
    .AddControllersWithViews(options =>
    {
        options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
        options.Filters.Add(new ForbiddenExceptionFilter());
    })
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await DatabaseSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);
}
else
{
    app.UseHsts();
}

app.UseExceptionHandler("/Home/Error");
// Friendly status pages for the browser UI; API clients get bare status codes and problem details.
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}"));

app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();
app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// Exposed for WebApplicationFactory in integration tests.
public partial class Program;
