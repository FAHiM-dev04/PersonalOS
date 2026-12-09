using Microsoft.Extensions.DependencyInjection;
using PersonalOS.Application.Services;

namespace PersonalOS.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<AcademicService>();
        services.AddScoped<FinanceService>();
        services.AddScoped<StudyService>();
        services.AddScoped<PlannerService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<SettingsService>();
        return services;
    }
}
