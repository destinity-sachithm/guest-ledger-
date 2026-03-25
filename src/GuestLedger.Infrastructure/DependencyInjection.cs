using GuestLedger.Domain.Interfaces;
using GuestLedger.Infrastructure.Data;
using GuestLedger.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GuestLedger.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // EF Core DbContext
        services.AddDbContext<HotelDbContext>(options =>
            options.UseSqlServer(configuration.GetConnectionString("HotelResWeb"),
                sqlOptions => sqlOptions.CommandTimeout(120))
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

        // Repositories
        services.AddScoped<IPropertyRepository, PropertyRepository>();
        services.AddScoped<IHotelDateRepository, HotelDateRepository>();
        services.AddScoped<IGuestLedgerRepository, GuestLedgerRepository>();
        services.AddScoped<IReconciliationRepository, ReconciliationRepository>();
        services.AddScoped<IRoomRevenueRepository, RoomRevenueRepository>();
        services.AddScoped<IExtraPostingRepository, ExtraPostingRepository>();
        services.AddScoped<IPosComparisonRepository, PosComparisonRepository>();
        services.AddScoped<IExtraVsFolioRepository, ExtraVsFolioRepository>();
        services.AddScoped<IGlBreakdownRepository, GlBreakdownRepository>();
        services.AddScoped<IGlDeepAnalysisRepository, GlDeepAnalysisRepository>();
        return services;
    }
}
