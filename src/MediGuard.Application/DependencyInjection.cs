using MediGuard.Application.Administration;
using MediGuard.Application.Auditing;
using MediGuard.Application.Catalogue;
using MediGuard.Application.Catalogue.Nrces;
using MediGuard.Application.Reviews;
using MediGuard.Application.Screening;
using MediGuard.Detection;
using Microsoft.Extensions.DependencyInjection;

namespace MediGuard.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, DetectionOptions detectionOptions)
    {
        ArgumentNullException.ThrowIfNull(detectionOptions);

        services.AddSingleton(detectionOptions);
        services.AddSingleton(new LasaDetector(detectionOptions));

        services.AddScoped<AuditLog>();
        services.AddScoped<CatalogueService>();
        services.AddScoped<NrcesImportService>();
        services.AddScoped<ScreeningService>();
        services.AddScoped<CatalogueReviewService>();
        services.AddScoped<CatalogueReviewProcessor>();
        services.AddScoped<OrganisationService>();

        return services;
    }
}
