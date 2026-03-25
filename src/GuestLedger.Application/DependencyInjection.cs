using FluentValidation;
using GuestLedger.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace GuestLedger.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<ReconciliationService>();
        services.AddScoped<ReconciliationService>();
        return services;
    }
}
