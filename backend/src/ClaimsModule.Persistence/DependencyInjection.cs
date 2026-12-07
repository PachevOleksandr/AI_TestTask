using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ClaimsModule.Application.Abstractions;

namespace ClaimsModule.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddScoped<IIdempotencyStore, EfIdempotencyStore>();
        services.AddScoped<IReferenceDataReader, EfReferenceDataReader>();
        services.AddScoped<IAuditLogService, EfAuditLogService>();
        services.AddScoped<IClaimCreationStore, EfClaimCreationStore>();
        services.AddScoped<IClaimReadStore, EfClaimReadStore>();
        services.AddScoped<IClaimDocumentStore, EfClaimDocumentStore>();
        services.AddScoped<IValidationAcknowledgementStore, EfValidationAcknowledgementStore>();
        services.AddScoped<IClaimPartyStore, EfClaimPartyStore>();
        services.AddScoped<IClaimLifecycleStore, EfClaimLifecycleStore>();
        services.AddScoped<IReserveStore, EfReserveStore>();
        services.AddScoped<IReservePostingOutboxStore, EfReservePostingOutboxStore>();
        services.AddScoped<IReservePostingJobHandler, EfReservePostingJobHandler>();
        services.AddScoped<IReservePostingFailureHandler, EfReservePostingJobHandler>();
        services.AddScoped<ISlaMonitoringJobHandler, SlaMonitoringJobHandler>();
        services.AddDbContext<ClaimsDbContext>(options =>
            options.UseSqlServer(connectionString, sqlServerOptions =>
                sqlServerOptions.EnableRetryOnFailure()));

        return services;
    }
}
