using EProcurement.Application.Rbac;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace EProcurement.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IPermissionEvaluator, PermissionEvaluator>();
        services.AddScoped<IPermissionAssignmentSource, DenyAllPermissionAssignmentSource>();
        services.AddValidatorsFromAssemblyContaining<AssemblyMarker>();
        return services;
    }
}
