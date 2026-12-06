using System.Reflection;
using AutoMapper;
using ClaimsModule.Application.Behaviors;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(
        this IServiceCollection services,
        string? autoMapperLicenseKey = null)
    {
        Assembly assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(assembly);
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
            configuration.AddOpenBehavior(typeof(IdempotencyBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        services.AddAutoMapper(mapperConfiguration =>
        {
            if (!string.IsNullOrWhiteSpace(autoMapperLicenseKey))
            {
                mapperConfiguration.LicenseKey = autoMapperLicenseKey;
            }
        }, assembly);

        return services;
    }
}
